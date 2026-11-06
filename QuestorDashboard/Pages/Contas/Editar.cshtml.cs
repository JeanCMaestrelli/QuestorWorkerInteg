using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using QuestorDashboard.Services;
namespace QuestorDashboard.Pages.Contas;
public sealed class EditarModel(MapeamentoRepository repository) : PageModel
{
    [BindProperty(SupportsGet = true), Required, StringLength(14)] public string Codigo { get; set; } = "";
    [BindProperty, Required(ErrorMessage = "Selecione uma conta Questor."), StringLength(20)] public string Destino { get; set; } = "";
    [BindProperty] public int? IdEsperado { get; set; }
    [BindProperty, StringLength(20)] public string? DestinoAnterior { get; set; }
    public string? NomeOrigem { get; private set; }
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(Codigo) || Codigo.Length > 14) return BadRequest();
        NomeOrigem = await repository.NomeOrigemAsync(Codigo, ct);
        if (NomeOrigem is null) return NotFound();
        var map = await repository.ObterAsync(Codigo, ct);
        IdEsperado = map?.Id; Destino = map?.ContactbQuestor ?? ""; DestinoAnterior = map?.ContactbQuestor;
        ModelState.Clear(); return Page();
    }
    public async Task<IActionResult> OnGetContasAsync(string? busca, CancellationToken ct)
    {
        if (busca?.Length > 100) return BadRequest();
        return new JsonResult(await repository.BuscarDestinoAsync(busca, ct));
    }
    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        NomeOrigem = await repository.NomeOrigemAsync(Codigo, ct);
        if (!ModelState.IsValid) return Page();
        try
        {
            await repository.SalvarAsync(Codigo, Destino.Trim(), IdEsperado, DestinoAnterior, User.Identity?.Name ?? "", ct);
            TempData["Sucesso"] = $"Relacionamento da conta {Codigo} salvo com sucesso.";
            return RedirectToPage("/Contas/Index");
        }
        catch (InvalidOperationException ex) { ModelState.AddModelError("", ex.Message); return Page(); }
    }
}
