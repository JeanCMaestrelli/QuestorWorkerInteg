using QuestorDashboard.Services;
namespace QuestorDashboard.Pages.Lancamentos;
public sealed class IndexModel(PainelRepository repository) : ConsultaPage
{
    public List<ItemResumo> Itens { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct)
    { var result = await repository.ItensAsync(Filtro, ct); Itens = result.Dados; Total = result.Total; }
}
