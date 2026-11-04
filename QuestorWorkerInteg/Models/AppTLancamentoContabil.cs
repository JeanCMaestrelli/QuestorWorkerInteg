using System;
using System.Collections.Generic;

namespace QuestorWorkerInteg.Models;

public partial class AppTLancamentoContabil
{
    public string? HashChave { get; set; }

    public DateTime? DtSync { get; set; }

    public int? NrOrg { get; set; }

    public string? CdFilial { get; set; }

    public string? CdEmpresa { get; set; }

    public DateOnly? DtEntrSaid { get; set; }

    public string? NrInsJurNf { get; set; }

    public string? CdCliente { get; set; }

    public string? CdForneced { get; set; }

    public string? NrLancCont { get; set; }

    public string? NrSeqLanc { get; set; }

    public string? CdDocuCont { get; set; }

    public string? CdContCtbl { get; set; }

    public string? IdTipoLanc { get; set; }

    public DateOnly? DtLancCont { get; set; }

    public decimal? VlLancamento { get; set; }

    public string? CdHistPadr { get; set; }

    public string? DsHistLanc { get; set; }

    public string? IdQuestor { get; set; }

    public bool? ExcTeknisa { get; set; }

    public DateTime? DtExcTeknisa { get; set; }

    public bool? IntQuestor { get; set; }

    public DateTime? DtIntQuestor { get; set; }

    public bool? ExcQuestor { get; set; }

    public DateTime? DtExcQuestor { get; set; }
}
