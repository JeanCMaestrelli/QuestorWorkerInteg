using QuestorWorkerInteg.DTOs;

namespace QuestorWorkerInteg.Services;

public interface ILancamentoContabilRepository
{
    Task ValidarEnvioAsync(LancamentoContabilCorrelacaoDto correlacao, CancellationToken cancellationToken = default);
    Task<int> RegistrarRetornosAsync(IReadOnlyCollection<LancamentoContabilRetornoDto> retornos, CancellationToken cancellationToken = default);
}
