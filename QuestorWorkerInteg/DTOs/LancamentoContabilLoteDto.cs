using QuestorWorkerInteg.Models;

namespace QuestorWorkerInteg.DTOs;

public sealed record LancamentoContabilLoteDto(int LancamentosGerados, int RateiosGerados, int Inconsistencias)
{
    public string BodyImportacaoJson { get; init; } = string.Empty;
    public string ValidacaoJson { get; init; } = string.Empty;
    public List<IntegracaoItem> ItensControle { get; init; } = new();
}
