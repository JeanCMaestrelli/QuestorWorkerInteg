using System;

namespace QuestorWorkerInteg.Models;

public partial class AppQContaContabil
{
    public int Id { get; set; }

    public string? CodigoEmpresa { get; set; }

    public string? Contactb { get; set; }

    public string? TipoConta { get; set; }

    public string? ClassifConta { get; set; }

    public string? DescrConta { get; set; }

    public string? ApelidoConta { get; set; }

    public string? ContaImob { get; set; }

    public string? TipoControleContabil { get; set; }

    public string? DescrContaAux { get; set; }

    public string? TipoContaAux { get; set; }

    public string? InscrFederal { get; set; }

    public string? DescrContaCliFor { get; set; }

    public DateTime? DataCriacao { get; set; }

    public DateTime? DataAtualizacao { get; set; }
}