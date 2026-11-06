using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using QuestorDashboard.Services;

namespace QuestorDashboard.Pages;
public abstract class ConsultaPage : PageModel
{
    [BindProperty(SupportsGet = true)] public Filtro Filtro { get; set; } = new();
    public int Total { get; set; }
    public int Paginas => Math.Max(1, (int)Math.Ceiling(Total / (double)PainelRepository.TamanhoPagina));
    public string LinkPagina(HttpRequest request, int pagina)
    {
        var query = request.Query.ToDictionary(x => x.Key, x => (string?)x.Value.ToString(), StringComparer.OrdinalIgnoreCase);
        query["Filtro.Pagina"] = pagina.ToString();
        return QueryHelpers.AddQueryString(request.PathBase + request.Path, query);
    }
}
