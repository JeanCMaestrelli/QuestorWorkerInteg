using QuestorDashboard.Services;
namespace QuestorDashboard.Pages.Lotes;
public sealed class IndexModel(PainelRepository repository) : ConsultaPage
{
    public List<LoteResumo> Lotes { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct)
    { var result = await repository.LotesAsync(Filtro, ct); Lotes = result.Dados; Total = result.Total; }
}
