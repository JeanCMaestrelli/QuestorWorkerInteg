using Newtonsoft.Json.Linq;

namespace QuestorWorkerInteg.DTOs;

public sealed class ExclusaoLancamentoContabilDto
{
    public string HashChave { get; set; } = string.Empty;
    public string IdQuestor { get; set; } = string.Empty;
    public int CodigoEmpresa { get; set; }
    public DateOnly DataLancamento { get; set; }
}

public sealed class ExclusaoLancamentoEnvioDto
{
    public ExclusaoLancamentoContabilDto Origem { get; set; } = new();
    public string Identificador { get; set; } = string.Empty;
    public string Etapa { get; set; } = "SOLICITACAO";
    public bool EnvioIniciado { get; set; }
    public string ArquivoResposta { get; set; } = string.Empty;
    public DateTime CriadoEm { get; set; } = DateTime.Now;
}

public sealed class ExclusaoLancamentoRespostaDto
{
    public int HttpStatusCode { get; set; }
    public bool SessaoExpirada { get; set; }
    public JToken Conteudo { get; set; } = JValue.CreateNull();
}
