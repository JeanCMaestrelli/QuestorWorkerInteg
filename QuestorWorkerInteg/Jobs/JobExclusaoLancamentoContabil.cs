using QuestorWorkerInteg.QuestorAPI;
using QuestorWorkerInteg.Services;

namespace QuestorWorkerInteg.Jobs;

public sealed class JobExclusaoLancamentoContabil
{
    private readonly IConfiguration _configuration;
    private readonly ApiMethods _api;
    private readonly IExclusaoLancamentoContabilRepository _repository;
    private readonly ILogger<JobExclusaoLancamentoContabil> _logger;

    public JobExclusaoLancamentoContabil(IConfiguration configuration, ApiMethods api,
        IExclusaoLancamentoContabilRepository repository, ILogger<JobExclusaoLancamentoContabil> logger)
    {
        _configuration = configuration;
        _api = api;
        _repository = repository;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (!_configuration.GetValue<bool>("ExclusaoLancamentosContabeis:Ativo"))
        {
            _logger.LogInformation("Exclusão de lançamentos desativada na configuração.");
            return;
        }

        var empresa = _configuration.GetValue<int>("LancamentosContabeis:CodigoEmpresaQuestor");
        var limite = _configuration.GetValue<int>("ExclusaoLancamentosContabeis:LimiteLancamentosPorExecucao", 1);
        if (empresa <= 0 || limite < 0) throw new InvalidOperationException("Empresa ou limite de exclusão inválidos.");
        var diretorio = _configuration["ExclusaoLancamentosContabeis:DiretorioSaida"] ?? "outbox/exclusoes";
        diretorio = Path.GetFullPath(Path.IsPathRooted(diretorio) ? diretorio : Path.Combine(AppContext.BaseDirectory, diretorio));

        if (await _api.RetomarExclusaoLancamentoAsync(diretorio, empresa, cancellationToken)) return;

        var pendentes = await _repository.BuscarPendentesAsync(empresa, limite, cancellationToken);
        _logger.LogInformation("Exclusões selecionadas: {Quantidade}.", pendentes.Count);
        foreach (var origem in pendentes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Interrompe no primeiro erro para manter o tratamento operacional da importação.
            await _api.ExcluirLancamentoContabilAsync(origem, diretorio, cancellationToken);
        }
    }
}
