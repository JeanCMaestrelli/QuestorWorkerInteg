using System;
using System.Collections.Generic;

namespace QuestorWorkerInteg.Models;

public partial class AppGUsuario
{
    public int CdUsuario { get; set; }

    public string? Nome { get; set; }

    public string? Email { get; set; }

    public string? Senha { get; set; }

    public DateTime? DtCriacao { get; set; }

    public int? UsrCriacao { get; set; }

    public DateTime? DtUltAtualizacao { get; set; }

    public int? UsrUltAtualizacao { get; set; }

    public bool? Status { get; set; }
}
