using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuestorDashboard.Services;
namespace QuestorDashboard.Pages.Contas;
public sealed class IndexModel(MapeamentoRepository repository, IAuthorizationService authorization) : ConsultaPage
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public string? Situacao { get; set; }
    public List<ContaResumo> Contas { get; private set; } = [];
    public int Mapeadas { get; private set; }
    public int SemMapa { get; private set; }
    public bool PodeEditar { get; private set; }
    public async Task OnGetAsync(CancellationToken ct)
    {
        Busca = Busca?.Trim(); if (Busca?.Length > 100) Busca = Busca[..100];
        var result = await repository.ListarAsync(Busca, Situacao, Filtro.Pagina, ct);
        Contas = result.Dados; Total = result.Total; Mapeadas = result.Mapeadas; SemMapa = result.SemMapa;
        Filtro.Pagina = Math.Clamp(Filtro.Pagina, 1, Paginas);
        PodeEditar = (await authorization.AuthorizeAsync(User, "EditarMapeamento")).Succeeded;
    }
}
