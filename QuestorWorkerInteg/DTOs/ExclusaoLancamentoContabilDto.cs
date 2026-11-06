namespace QuestorWorkerInteg.DTOs;

public sealed class ExclusaoLancamentoContabilDto
{
    public string HashChave { get; set; } = string.Empty;
    public string IdQuestor { get; set; } = string.Empty;
    public int CodigoEmpresa { get; set; }
    public DateOnly DataLancamento { get; set; }
}
