using QuestorWorkerInteg.Services;
using QuestorWorkerInteg.QuestorAPI;

namespace QuestorWorkerInteg.Jobs;

public sealed class JobLancamentoContabil
{
    private readonly LancamentoContabilLayoutService _layoutService;
    private readonly ILogger<JobLancamentoContabil> _logger;
    private readonly ApiMethods _apiMethods;
    private readonly IConfiguration _configuration;

    public JobLancamentoContabil(
        LancamentoContabilLayoutService layoutService,
        ApiMethods apiMethods,
        IConfiguration configuration,
        ILogger<JobLancamentoContabil> logger)
    {
        _layoutService = layoutService;
        _apiMethods = apiMethods;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var diretorio = _configuration["LancamentosContabeis:DiretorioSaida"] ?? "outbox/lancamentos";

        diretorio = Path.IsPathRooted(diretorio) ? diretorio : Path.Combine(AppContext.BaseDirectory, diretorio);

        var codigoEmpresa = _configuration["LancamentosContabeis:CodigoEmpresaQuestor"]
            ?? throw new InvalidOperationException("LancamentosContabeis:CodigoEmpresaQuestor não foi configurado.");

        if (await _apiMethods.RetomarEnvioLancamentosAsync(diretorio, codigoEmpresa, cancellationToken))
        {
            return;
        }

        var resultado = await _layoutService.PrepararArquivoAsync(cancellationToken);

        _logger.LogInformation("Total do Lote: {total}, Lançamentos: {Lancamentos}, rateios: {Rateios}, inconsistências: {Inconsistencias}",
            (resultado.LancamentosGerados+ resultado.Inconsistencias),
            resultado.LancamentosGerados,
            resultado.RateiosGerados,
            resultado.Inconsistencias);

        if (resultado.LancamentosGerados == 0)
        {
            _logger.LogInformation("Nenhum registro contábil apto para envio nesta execução.");
            return;
        }

        var response = await _apiMethods.ImportarLancamentosContabeisAsync(resultado, codigoEmpresa, cancellationToken);
         if (!response.IsOk)
        {
            throw new InvalidOperationException("Falha ao importar lançamentos no Questor.");
        }
    }
}
