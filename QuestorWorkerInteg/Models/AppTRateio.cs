using System;
using System.Collections.Generic;

namespace QuestorWorkerInteg.Models;

public partial class AppTRateio
{
    public string? CdFilial { get; set; }

    public string? NrLancCont { get; set; }

    public string? IdTipoLanc { get; set; }

    public string? ContaCredito { get; set; }

    public string? ContaDebico { get; set; }

    public string? CdCentCusto { get; set; }

    public decimal? VlRateio { get; set; }
}
