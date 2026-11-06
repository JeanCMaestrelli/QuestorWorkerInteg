namespace QuestorWorkerInteg.Models;

public sealed class IntegracaoLote
{
    public long Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string CodigoEmpresa { get; set; } = string.Empty;
    public string Status { get; set; } = "PREPARADO";
    public bool Finalizado { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.Now;
    public DateTime? FinalizadoEm { get; set; }
    public int Lancamentos { get; set; }
    public int Rateios { get; set; }
    public int Inconsistencias { get; set; }
    public int Integrados { get; set; }
    public int Recusados { get; set; }
    public string ValidacaoJson { get; set; } = string.Empty;
    public string? Erro { get; set; }
    public List<IntegracaoItem> Itens { get; set; } = new();
    public List<IntegracaoTentativa> Tentativas { get; set; } = new();
}

public sealed class IntegracaoItem
{
    public long Id { get; set; }
    public long LoteId { get; set; }
    public string HashChave { get; set; } = string.Empty;
    public int NumeroLinha { get; set; }
    public string? CdFilial { get; set; }
    public string? NrLancCont { get; set; }
    public string? IdQuestor { get; set; }
    public string Status { get; set; } = "PENDENTE";
    public string? Erro { get; set; }
}

public sealed class IntegracaoTentativa
{
    public long Id { get; set; }
    public long LoteId { get; set; }
    public string Etapa { get; set; } = string.Empty;
    public string Status { get; set; } = "PREPARADO";
    public string Requisicao { get; set; } = string.Empty;
    public string? Resposta { get; set; }
    public int? HttpStatusCode { get; set; }
    public bool SessaoExpirada { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.Now;
    public DateTime? EnviadoEm { get; set; }
    public DateTime? RespondidoEm { get; set; }
    public string? Erro { get; set; }
}
