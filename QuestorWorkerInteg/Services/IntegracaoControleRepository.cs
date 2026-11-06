using Microsoft.EntityFrameworkCore;
using QuestorWorkerInteg.Context;
using QuestorWorkerInteg.DTOs;
using QuestorWorkerInteg.Models;
using System.Data.Common;

namespace QuestorWorkerInteg.Services;

public sealed class IntegracaoControleRepository
{
    private readonly IServiceScopeFactory _scopes;
    public IntegracaoControleRepository(IServiceScopeFactory scopes) => _scopes = scopes;

    public async Task<IAsyncDisposable> BloquearAsync(string empresa, CancellationToken ct)
    {
        var scope = _scopes.CreateAsyncScope();
        try
        {
            var db = scope.ServiceProvider.GetRequiredService<ApiTeknisaDbContext>();
            var migrations = await db.Database.GetAppliedMigrationsAsync(ct);
            if (!migrations.Contains("20261105232726_RemoverOrigemJsonControle"))
                throw new InvalidOperationException("O controle no banco exige a migration RemoverOrigemJsonControle. Aplicar as migrations pendentes antes de executar o Worker.");
            await db.Database.OpenConnectionAsync(ct);
            var connection = db.Database.GetDbConnection();
            var nome = $"Questor:{connection.Database.ToLowerInvariant()}:{empresa}";
            if (nome.Length > 64) throw new InvalidOperationException("Nome do bloqueio de integração excede o limite do MySQL.");
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT GET_LOCK(@nome, 0)";
            var parameter = command.CreateParameter(); parameter.ParameterName = "@nome"; parameter.Value = nome;
            command.Parameters.Add(parameter);
            if (Convert.ToInt32(await command.ExecuteScalarAsync(ct)) != 1)
                throw new InvalidOperationException("Outra instância está processando a integração desta empresa.");
            return new Bloqueio(scope, connection, nome);
        }
        catch { await scope.DisposeAsync(); throw; }
    }

    private sealed class Bloqueio(AsyncServiceScope scope, DbConnection connection, string nome) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT RELEASE_LOCK(@nome)";
                var parameter = cmd.CreateParameter(); parameter.ParameterName = "@nome"; parameter.Value = nome;
                cmd.Parameters.Add(parameter);
                await cmd.ExecuteScalarAsync(CancellationToken.None);
            }
            finally { await scope.DisposeAsync(); }
        }
    }

    public async Task<IntegracaoLote?> BuscarPendenteAsync(string tipo, string empresa, CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApiTeknisaDbContext>();
        return await db.IntegracaoLotes.AsNoTracking().AsSplitQuery().Include(x => x.Itens).Include(x => x.Tentativas)
            .Where(x => x.Tipo == tipo && x.CodigoEmpresa == empresa && !x.Finalizado)
            .OrderBy(x => x.CriadoEm).ThenBy(x => x.Id).FirstOrDefaultAsync(ct);
    }

    public async Task<IntegracaoLote> ObterAsync(long id, CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ApiTeknisaDbContext>().IntegracaoLotes.AsNoTracking()
            .AsSplitQuery().Include(x => x.Itens).Include(x => x.Tentativas).SingleAsync(x => x.Id == id, ct);
    }

    public async Task CriarAsync(IntegracaoLote lote, CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApiTeknisaDbContext>();
        foreach (var item in lote.Itens) item.LoteId = lote.Id;
        foreach (var tentativa in lote.Tentativas) tentativa.LoteId = lote.Id;
        db.IntegracaoLotes.Add(lote);
        await db.SaveChangesAsync(ct);
    }

    public async Task AdicionarTentativaAsync(IntegracaoTentativa tentativa, CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApiTeknisaDbContext>();
        db.IntegracaoTentativas.Add(tentativa);
        await db.SaveChangesAsync(ct);
    }

    public async Task MarcarEnvioAsync(long id, CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApiTeknisaDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var tentativa = await db.IntegracaoTentativas.SingleAsync(x => x.Id == id, ct);
        if (tentativa.Status != "PREPARADO" || tentativa.Resposta != null)
            throw new InvalidOperationException("A tentativa já foi enviada; reenvio bloqueado.");
        tentativa.Status = "ENVIANDO"; tentativa.EnviadoEm = DateTime.Now;
        var lote = await db.IntegracaoLotes.SingleAsync(x => x.Id == tentativa.LoteId, ct);
        lote.Status = "ENVIANDO";
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task SalvarRespostaAsync(long id, IntegracaoRespostaDto resposta, CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApiTeknisaDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var tentativa = await db.IntegracaoTentativas.SingleAsync(x => x.Id == id, ct);
        if (tentativa.Resposta != null && (tentativa.Resposta != resposta.Conteudo
            || tentativa.HttpStatusCode != resposta.HttpStatusCode || tentativa.SessaoExpirada != resposta.SessaoExpirada))
            throw new InvalidOperationException("Já existe outro retorno para esta tentativa; conferir a contingência.");
        tentativa.Resposta = resposta.Conteudo; tentativa.HttpStatusCode = resposta.HttpStatusCode;
        tentativa.SessaoExpirada = resposta.SessaoExpirada; tentativa.Status = "RESPOSTA_RECEBIDA";
        tentativa.RespondidoEm ??= DateTime.Now;
        var lote = await db.IntegracaoLotes.SingleAsync(x => x.Id == tentativa.LoteId, ct);
        if (!lote.Finalizado) lote.Status = "RESPOSTA_RECEBIDA";
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task SalvarResultadoAsync(IntegracaoLote estado, CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApiTeknisaDbContext>();
        var lote = await db.IntegracaoLotes.Include(x => x.Itens).SingleAsync(x => x.Id == estado.Id, ct);
        lote.Status = estado.Status; lote.Erro = estado.Erro; lote.Finalizado = estado.Finalizado;
        lote.FinalizadoEm = estado.Finalizado ? lote.FinalizadoEm ?? DateTime.Now : null;
        lote.Integrados = estado.Itens.Count(x => x.Status is "INTEGRADO" or "EXCLUIDO");
        lote.Recusados = estado.Itens.Count(x => x.Status == "RECUSADO");
        foreach (var item in lote.Itens)
        {
            var origem = estado.Itens.Single(x => x.Id == item.Id);
            item.Status = origem.Status; item.IdQuestor = origem.IdQuestor; item.Erro = origem.Erro;
        }
        await db.SaveChangesAsync(ct);
    }
}
