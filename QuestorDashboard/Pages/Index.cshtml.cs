using QuestorDashboard.Services;
namespace QuestorDashboard.Pages;
public sealed class IndexModel(PainelRepository repository) : ConsultaPage
{
    public Indicadores Numeros { get; private set; } = new(0, 0, 0, 0, 0, 0);
    public List<LoteResumo> Lotes { get; private set; } = [];
    public List<DiaResumo> Dias { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct)
    {
        Numeros = await repository.IndicadoresAsync(Filtro, ct);
        Dias = await repository.DiasAsync(Filtro, ct);
        var result = await repository.LotesAsync(Filtro, ct);
        Lotes = result.Dados.Take(6).ToList(); Total = result.Total;
    }
}
