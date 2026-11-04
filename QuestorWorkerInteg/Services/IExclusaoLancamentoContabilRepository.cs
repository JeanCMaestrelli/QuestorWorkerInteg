using QuestorWorkerInteg.DTOs;

namespace QuestorWorkerInteg.Services;

public interface IExclusaoLancamentoContabilRepository
{
    Task<IReadOnlyList<ExclusaoLancamentoContabilDto>> BuscarPendentesAsync(int codigoEmpresa, int limite, CancellationToken cancellationToken);
    Task ValidarExclusaoAsync(ExclusaoLancamentoContabilDto origem, CancellationToken cancellationToken);
    Task RegistrarExclusaoAsync(ExclusaoLancamentoContabilDto origem, CancellationToken cancellationToken);
}
