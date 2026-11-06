using QuestorWorkerInteg.Services;

namespace QuestorWorkerInteg.Jobs;

public sealed class JobLancamentoContabil
{
    private readonly LancamentoContabilLayoutService _layout;
    private readonly IConfiguration _configuration;
    private readonly IntegracaoBancoService _integracao;
    private readonly IntegracaoContingenciaService _contingencia;

    public JobLancamentoContabil(LancamentoContabilLayoutService layout, IConfiguration configuration,
        IntegracaoBancoService integracao, IntegracaoContingenciaService contingencia)
    {
        _layout = layout;
        _configuration = configuration;
        _integracao = integracao;
        _contingencia = contingencia;
    }

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        try
        {
            var empresa = _configuration["LancamentosContabeis:CodigoEmpresaQuestor"]
                ?? throw new InvalidOperationException("Empresa Questor não configurada.");
            await _integracao.ImportarAsync(_layout, empresa, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is not IntegracaoLoteException)
        {
            await _contingencia.RegistrarErroAsync("IMPORTACAO", ex);
            throw;
        }
    }
}
