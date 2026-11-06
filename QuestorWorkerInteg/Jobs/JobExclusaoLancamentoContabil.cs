using QuestorWorkerInteg.Services;

namespace QuestorWorkerInteg.Jobs;

public sealed class JobExclusaoLancamentoContabil
{
    private readonly IConfiguration _configuration;
    private readonly IntegracaoBancoService _integracao;
    private readonly IntegracaoContingenciaService _contingencia;
    private readonly ILogger<JobExclusaoLancamentoContabil> _logger;

    public JobExclusaoLancamentoContabil(IConfiguration configuration, IntegracaoBancoService integracao,
        IntegracaoContingenciaService contingencia, ILogger<JobExclusaoLancamentoContabil> logger)
    {
        _configuration = configuration;
        _integracao = integracao;
        _contingencia = contingencia;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        try
        {
            if (!_configuration.GetValue<bool>("ExclusaoLancamentosContabeis:Ativo"))
            {
                _logger.LogInformation("Exclusão de lançamentos desativada na configuração.");
                return;
            }
            var empresa = _configuration.GetValue<int>("LancamentosContabeis:CodigoEmpresaQuestor");
            var limite = _configuration.GetValue<int>("ExclusaoLancamentosContabeis:LimiteLancamentosPorExecucao", 1);
            await _integracao.ExcluirAsync(empresa, limite, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is not IntegracaoLoteException)
        {
            await _contingencia.RegistrarErroAsync("EXCLUSAO", ex);
            throw;
        }
    }
}
