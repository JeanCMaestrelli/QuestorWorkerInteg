using System.Text;
using Microsoft.AspNetCore.Mvc;
using QuestorDashboard.Services;
using QuestorWorkerInteg.Models;
namespace QuestorDashboard.Pages.Lotes;
public sealed class DetalhesModel(PainelRepository repository) : ConsultaPage
{
    public IntegracaoLote Lote { get; private set; } = null!;
    public List<ItemResumo> Itens { get; private set; } = [];
    public List<IntegracaoTentativa> Tentativas { get; private set; } = [];
    public async Task<IActionResult> OnGetAsync(long id, CancellationToken ct)
    {
        var lote = await repository.LoteAsync(id, ct);
        if (lote is null) return NotFound();
        Lote = lote;
        Filtro.Normalizar();
        var result = await repository.ItensAsync(Filtro, ct, id);
        Itens = result.Dados; Total = result.Total;
        Tentativas = await repository.TentativasAsync(id, ct);
        return Page();
    }
    public async Task<IActionResult> OnGetConteudoAsync(long id, long tentativaId, string tipo, CancellationToken ct)
    {
        if (tipo is not ("requisicao" or "resposta")) return BadRequest();
        var json = await repository.ConteudoAsync(id, tentativaId, tipo == "resposta", ct);
        if (json is null) return NotFound();
        // Acesso autenticado, conteúdo servido como arquivo; nunca interpretado como HTML.
        return File(Encoding.UTF8.GetBytes(json), "application/json; charset=utf-8", $"lote_{id}_tentativa_{tentativaId}_{tipo}.json");
    }
}
