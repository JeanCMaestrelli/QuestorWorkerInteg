using Microsoft.EntityFrameworkCore;
using QuestorWorkerInteg.Context;
using QuestorWorkerInteg.Models;

namespace QuestorDashboard.Services;

public sealed record LoteResumo(long Id, string Tipo, string Status, string Empresa, bool Finalizado,
    DateTime CriadoEm, DateTime? FinalizadoEm, int Lancamentos, int Integrados, int Recusados, int Inconsistencias, int Rateios);
public sealed record ItemResumo(long Id, long LoteId, string Operacao, DateTime CriadoEm, string HashChave,
    int NumeroLinha, string? Filial, string? Lancamento, string? IdQuestor, string Status, string? Erro);
public sealed record DiaResumo(DateTime Dia, int Integrados, int Recusados, int Inconsistencias);
public sealed record Indicadores(int Lotes, int Integrados, int Excluidos, int Recusados, int Inconsistencias, int Pendentes);
public sealed class Filtro
{
    public DateTime? Inicio { get; set; }
    public DateTime? Fim { get; set; }
    public string? Tipo { get; set; }
    public string? Status { get; set; }
    public string? Busca { get; set; }
    public int Pagina { get; set; } = 1;
    public void Normalizar()
    {
        Inicio = (Inicio ?? Apresentacao.Agora.Date.AddDays(-29)).Date;
        Fim = (Fim ?? Apresentacao.Agora.Date).Date;
        Inicio = new DateTime(Math.Clamp(Inicio.Value.Ticks, new DateTime(2000, 1, 1).Ticks, new DateTime(2100, 12, 31).Ticks));
        Fim = new DateTime(Math.Clamp(Fim.Value.Ticks, new DateTime(2000, 1, 1).Ticks, new DateTime(2100, 12, 31).Ticks));
        if (Inicio > Fim) (Inicio, Fim) = (Fim, Inicio);
        Pagina = Math.Clamp(Pagina, 1, 100000);
        Busca = Busca?.Trim();
        if (Busca?.Length > 100) Busca = Busca[..100];
    }
}

public sealed class PainelRepository(ApiTeknisaDbContext db, IConfiguration configuration)
{
    public const int TamanhoPagina = 20;
    public string Empresa => configuration["Dashboard:CodigoEmpresa"] ?? "1075";
    private IQueryable<IntegracaoLote> Base => db.IntegracaoLotes.AsNoTracking().Where(x => x.CodigoEmpresa == Empresa);
    private IQueryable<IntegracaoLote> Filtrar(Filtro f, bool status = true)
    {
        f.Normalizar();
        var fim = f.Fim!.Value.AddDays(1);
        var q = Base.Where(x => x.CriadoEm >= f.Inicio && x.CriadoEm < fim);
        if (f.Tipo is "IMPORTACAO" or "EXCLUSAO") q = q.Where(x => x.Tipo == f.Tipo);
        if (status && !string.IsNullOrWhiteSpace(f.Status)) q = q.Where(x => x.Status == f.Status);
        if (!string.IsNullOrWhiteSpace(f.Busca))
        {
            var busca = f.Busca;
            long.TryParse(busca, out var id);
            q = q.Where(x => x.Id == id || x.Itens.Any(i => i.HashChave.Contains(busca)
                || (i.NrLancCont != null && i.NrLancCont.Contains(busca)) || (i.IdQuestor != null && i.IdQuestor.Contains(busca))));
        }
        return q;
    }
    private static IQueryable<LoteResumo> Resumo(IQueryable<IntegracaoLote> q) => q.Select(x => new LoteResumo(
        x.Id, x.Tipo, x.Status, x.CodigoEmpresa, x.Finalizado, x.CriadoEm, x.FinalizadoEm,
        x.Lancamentos, x.Integrados, x.Recusados, x.Inconsistencias, x.Rateios));
    public async Task<Indicadores> IndicadoresAsync(Filtro f, CancellationToken ct)
    {
        var q = Filtrar(f);
        var stats = await q.GroupBy(x => 1).Select(g => new {
            Lotes = g.Count(), Integrados = g.Sum(x => x.Tipo == "IMPORTACAO" ? x.Integrados : 0),
            Excluidos = g.Sum(x => x.Tipo == "EXCLUSAO" ? x.Integrados : 0),
            Recusados = g.Sum(x => x.Recusados), Inconsistencias = g.Sum(x => x.Inconsistencias)
        }).SingleOrDefaultAsync(ct);
        var pending = await Base.CountAsync(x => !x.Finalizado, ct);
        return new(stats?.Lotes ?? 0, stats?.Integrados ?? 0, stats?.Excluidos ?? 0,
            stats?.Recusados ?? 0, stats?.Inconsistencias ?? 0, pending);
    }
    public async Task<List<DiaResumo>> DiasAsync(Filtro f, CancellationToken ct)
    {
        var rows = await Filtrar(f).GroupBy(x => x.CriadoEm.Date)
            .Select(g => new { Dia = g.Key, Integrados = g.Sum(x => x.Integrados),
                Recusados = g.Sum(x => x.Recusados), Inconsistencias = g.Sum(x => x.Inconsistencias) })
            .OrderBy(x => x.Dia).ToListAsync(ct);
        return rows.Select(x => new DiaResumo(x.Dia, x.Integrados, x.Recusados, x.Inconsistencias)).ToList();
    }
    public async Task<(List<LoteResumo> Dados, int Total)> LotesAsync(Filtro f, CancellationToken ct)
    {
        var q = Filtrar(f);
        var total = await q.CountAsync(ct);
        f.Pagina = Math.Min(f.Pagina, Math.Max(1, (int)Math.Ceiling(total / (double)TamanhoPagina)));
        return (await Resumo(q.OrderByDescending(x => x.Id).Skip((f.Pagina - 1) * TamanhoPagina)
            .Take(TamanhoPagina)).ToListAsync(ct), total);
    }
    public async Task<(List<ItemResumo> Dados, int Total)> ItensAsync(Filtro f, CancellationToken ct, long? loteId = null)
    {
        var lots = loteId.HasValue ? Base.Where(x => x.Id == loteId) : Filtrar(f, status: false);
        var q = from i in db.IntegracaoItens.AsNoTracking()
                join l in lots on i.LoteId equals l.Id
                select new { i.Id, LoteId = l.Id, Operacao = l.Tipo, l.CriadoEm, i.HashChave, i.NumeroLinha,
                    Filial = i.CdFilial, Lancamento = i.NrLancCont, i.IdQuestor, i.Status, i.Erro };
        if (!string.IsNullOrWhiteSpace(f.Status)) q = q.Where(x => x.Status == f.Status);
        if (!string.IsNullOrWhiteSpace(f.Busca)) q = q.Where(x => x.HashChave.Contains(f.Busca)
            || (x.Lancamento != null && x.Lancamento.Contains(f.Busca)) || (x.IdQuestor != null && x.IdQuestor.Contains(f.Busca)));
        var total = await q.CountAsync(ct);
        f.Pagina = Math.Clamp(f.Pagina, 1, Math.Max(1, (int)Math.Ceiling(total / (double)TamanhoPagina)));
        var rows = await q.OrderByDescending(x => x.LoteId).ThenBy(x => x.Id)
            .Skip((f.Pagina - 1) * TamanhoPagina).Take(TamanhoPagina).ToListAsync(ct);
        return (rows.Select(x => new ItemResumo(x.Id, x.LoteId, x.Operacao, x.CriadoEm, x.HashChave,
            x.NumeroLinha, x.Filial, x.Lancamento, x.IdQuestor, x.Status, x.Erro)).ToList(), total);
    }
    public Task<IntegracaoLote?> LoteAsync(long id, CancellationToken ct) => Base.SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<List<IntegracaoTentativa>> TentativasAsync(long id, CancellationToken ct) =>
        db.IntegracaoTentativas.AsNoTracking().Where(x => x.LoteId == id && Base.Any(l => l.Id == x.LoteId))
            .Select(x => new IntegracaoTentativa { Id = x.Id, LoteId = x.LoteId, Etapa = x.Etapa,
                Status = x.Status, HttpStatusCode = x.HttpStatusCode, SessaoExpirada = x.SessaoExpirada,
                CriadoEm = x.CriadoEm, EnviadoEm = x.EnviadoEm, RespondidoEm = x.RespondidoEm, Erro = x.Erro })
            .OrderBy(x => x.Id).ToListAsync(ct);
    public async Task<string?> ConteudoAsync(long loteId, long tentativaId, bool response, CancellationToken ct)
    {
        var q = db.IntegracaoTentativas.AsNoTracking().Where(t => t.Id == tentativaId && t.LoteId == loteId
            && Base.Any(l => l.Id == t.LoteId));
        return response ? await q.Select(x => x.Resposta).SingleOrDefaultAsync(ct)
            : await q.Select(x => x.Requisicao).SingleOrDefaultAsync(ct);
    }
}
