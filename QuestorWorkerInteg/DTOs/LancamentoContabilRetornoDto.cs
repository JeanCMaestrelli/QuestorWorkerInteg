namespace QuestorWorkerInteg.DTOs;

public sealed class LancamentoContabilRetornoDto
{
    public LancamentoContabilLinhaOrigemDto Origem { get; init; } = new();
    public string? CodigoEmpresa { get; init; }
    public string? IdQuestor { get; init; }
    public string? Erro { get; set; }
    public bool Completo => IdQuestor != null && string.IsNullOrWhiteSpace(Erro);
}
