using Microsoft.EntityFrameworkCore;
using QuestorWorkerInteg.Context;
using QuestorWorkerInteg.Models;
namespace QuestorDashboard.Services;

public sealed record ContaResumo(string Codigo, string? Descricao, int? MapeamentoId, string? ContaQuestor, string? DescricaoQuestor);
public sealed record OpcaoConta(string Codigo, string? Descricao);
public sealed class MapeamentoRepository(ApiTeknisaDbContext db, IConfiguration config, ILogger<MapeamentoRepository> logger)
{
    private string Empresa => config["Dashboard:CodigoEmpresa"] ?? "1075";
    public async Task<(List<ContaResumo> Dados, int Total, int Mapeadas, int SemMapa)> ListarAsync(string? busca, string? situacao, int pagina, CancellationToken ct)
    {
        var origem = db.AppVContaContabils.AsNoTracking().Where(x => x.CdContCtbl != null)
            .GroupBy(x => x.CdContCtbl).Select(g => new { Codigo = g.Key!, Descricao = g.Max(x => x.NmContCtbl) });
        var q = from o in origem
                join m in db.AppQContaContabilMapeamentos.AsNoTracking() on o.Codigo equals m.CdContCtblTeknisa into maps
                from m in maps.DefaultIfEmpty()
                select new { o.Codigo, o.Descricao, MapeamentoId = m == null ? (int?)null : m.Id,
                    ContaQuestor = m == null ? null : m.ContactbQuestor };
        var totalMap = await q.CountAsync(x => x.MapeamentoId != null, ct);
        var totalSem = await q.CountAsync(x => x.MapeamentoId == null, ct);
        if (situacao == "pendente") q = q.Where(x => x.MapeamentoId == null);
        if (situacao == "mapeada") q = q.Where(x => x.MapeamentoId != null);
        if (!string.IsNullOrWhiteSpace(busca)) q = q.Where(x => x.Codigo.Contains(busca)
            || (x.Descricao != null && x.Descricao.Contains(busca)) || (x.ContaQuestor != null && x.ContaQuestor.Contains(busca)));
        var total = await q.CountAsync(ct);
        pagina = Math.Clamp(pagina, 1, Math.Max(1, (int)Math.Ceiling(total / 20.0)));
        var rows = await q.OrderBy(x => x.Codigo).Skip((pagina - 1) * 20).Take(20).ToListAsync(ct);
        var codigos = rows.Where(x => x.ContaQuestor != null).Select(x => x.ContaQuestor!).ToArray();
        var destino = await db.AppQContaContabils.AsNoTracking().Where(x => x.CodigoEmpresa == Empresa && codigos.Contains(x.Contactb!))
            .Select(x => new { x.Contactb, x.DescrConta }).ToListAsync(ct);
        return (rows.Select(x => new ContaResumo(x.Codigo, x.Descricao, x.MapeamentoId, x.ContaQuestor,
            destino.FirstOrDefault(c => c.Contactb == x.ContaQuestor)?.DescrConta)).ToList(), total, totalMap, totalSem);
    }
    public async Task<List<OpcaoConta>> BuscarDestinoAsync(string? busca, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(busca) || busca.Length < 2) return [];
        busca = busca.Trim();
        var rows = await db.AppQContaContabils.AsNoTracking().Where(x => x.CodigoEmpresa == Empresa && x.Contactb != null
            && (x.Contactb.Contains(busca) || (x.DescrConta != null && x.DescrConta.Contains(busca))))
            .Select(x => new { Codigo = x.Contactb!, Descricao = x.DescrConta }).Distinct()
            .OrderBy(x => x.Codigo).Take(30).ToListAsync(ct);
        return rows.Select(x => new OpcaoConta(x.Codigo, x.Descricao)).ToList();
    }
    public Task<AppQContaContabilMapeamento?> ObterAsync(string codigo, CancellationToken ct) =>
        db.AppQContaContabilMapeamentos.AsNoTracking().SingleOrDefaultAsync(x => x.CdContCtblTeknisa == codigo, ct);
    public Task<string?> NomeOrigemAsync(string codigo, CancellationToken ct) => db.AppVContaContabils.AsNoTracking()
        .Where(x => x.CdContCtbl == codigo).Select(x => x.NmContCtbl).FirstOrDefaultAsync(ct);
    public async Task SalvarAsync(string origem, string destino, int? idEsperado, string? destinoAnterior, string usuario, CancellationToken ct)
    {
        if (!await db.AppVContaContabils.AnyAsync(x => x.CdContCtbl == origem, ct)) throw new InvalidOperationException("Conta Teknisa não encontrada.");
        if (!await db.AppQContaContabils.AnyAsync(x => x.CodigoEmpresa == Empresa && x.Contactb == destino, ct))
            throw new InvalidOperationException("Selecione uma conta Questor válida para a empresa configurada.");
        if (idEsperado.HasValue)
        {
            // Comparação atômica evita sobrescrever uma edição concorrente.
            var count = await db.AppQContaContabilMapeamentos.Where(x => x.Id == idEsperado && x.CdContCtblTeknisa == origem
                && x.ContactbQuestor == destinoAnterior).ExecuteUpdateAsync(s => s.SetProperty(x => x.ContactbQuestor, destino), ct);
            if (count != 1) throw new InvalidOperationException("Este relacionamento foi alterado por outra pessoa. Recarregue a página antes de salvar.");
        }
        else
        {
            db.AppQContaContabilMapeamentos.Add(new() { CdContCtblTeknisa = origem, ContactbQuestor = destino });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (ex.InnerException is MySqlConnector.MySqlException { Number: 1062 })
            { throw new InvalidOperationException("Esta conta já foi relacionada por outra pessoa. Recarregue a página.", ex); }
        }
        logger.LogInformation("De/para alterado por {Usuario}: conta Teknisa {Origem}, Questor anterior {Anterior}, novo {Destino}.", usuario, origem, destinoAnterior, destino);
    }
}
