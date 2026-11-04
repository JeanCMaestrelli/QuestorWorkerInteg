namespace QuestorWorkerInteg.DTOs;

public sealed class LancamentoContabilRetornoDto
{
    public LancamentoContabilLinhaOrigemDto Origem { get; init; } = new();
    public string? CodigoEmpresa { get; init; }
    public string? IdQuestor { get; init; }
    public string? Erro { get; set; }
    public bool Completo => IdQuestor != null && string.IsNullOrWhiteSpace(Erro);
}

public sealed class LancamentoContabilEnvioDto
{
    public string ArquivoBody { get; set; } = string.Empty;
    public string ArquivoCorrelacao { get; set; } = string.Empty;
    public string ArquivoResposta { get; set; } = string.Empty;
    public string Estado { get; set; } = "PREPARADO";
    public int? HttpStatusCode { get; set; }
    public bool SessaoExpirada { get; set; }
    public DateTime CriadoEm { get; set; }
}
