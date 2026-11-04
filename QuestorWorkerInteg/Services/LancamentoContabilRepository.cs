using Microsoft.EntityFrameworkCore;
using QuestorWorkerInteg.Context;
using QuestorWorkerInteg.DTOs;

namespace QuestorWorkerInteg.Services;

public sealed class LancamentoContabilRepository : ILancamentoContabilRepository
{
    private readonly ApiTeknisaDbContext _context;

    public LancamentoContabilRepository(ApiTeknisaDbContext context) => _context = context;

    public async Task ValidarEnvioAsync(LancamentoContabilCorrelacaoDto correlacao, CancellationToken cancellationToken = default)
    {
        var hashes = correlacao.Linhas.Select(x => x.HashChave).ToArray();

        if (hashes.Length == 0 || hashes.Any(string.IsNullOrWhiteSpace) || hashes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != hashes.Length)
            throw new InvalidOperationException("Informe exatamente um HASH_CHAVE por linha enviada.");

        var registros = await _context.AppTLancamentoContabils.AsNoTracking()
            .Where(x => hashes.Contains(x.HashChave!))
            .Select(x => new { x.HashChave, x.CdFilial, x.NrLancCont, x.ExcTeknisa, x.IntQuestor, x.IdQuestor })
            .ToListAsync(cancellationToken);

        if (registros.Count != hashes.Length
            || registros.Any(x => x.ExcTeknisa != false || x.IntQuestor != false || !string.IsNullOrWhiteSpace(x.IdQuestor)))
            throw new InvalidOperationException("O lote contém origem ausente, excluída ou já integrada; gere um novo body antes do envio.");

        foreach (var origem in correlacao.Linhas)
        {
            var registro = registros.Single(x => string.Equals(x.HashChave, origem.HashChave, StringComparison.OrdinalIgnoreCase));

            if (registro.CdFilial != origem.CdFilial || registro.NrLancCont != origem.NrLancCont)
                throw new InvalidOperationException("HASH_CHAVE não corresponde à filial e ao lançamento registrados na correlação.");
        }
    }

    public async Task<int> RegistrarRetornosAsync(
        IReadOnlyCollection<LancamentoContabilRetornoDto> retornos,
        CancellationToken cancellationToken = default)
    {
        var sucessos = retornos.Where(x => x.Completo).ToArray();
        if (sucessos.Length == 0) return 0;
        if (sucessos.Any(x => string.IsNullOrWhiteSpace(x.Origem.HashChave)
            || string.IsNullOrWhiteSpace(x.IdQuestor) || x.IdQuestor.Length > 255 || !x.IdQuestor.All(char.IsAsciiDigit)))
            throw new ArgumentException("HASH_CHAVE e chave contábil numérica são obrigatórios.", nameof(retornos));

        var hashes = sucessos.Select(x => x.Origem.HashChave).ToArray();
        if (hashes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != hashes.Length)
            throw new InvalidOperationException("Um registro de origem recebeu mais de um retorno contábil.");

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var registros = await _context.AppTLancamentoContabils.AsNoTracking()
            .Where(x => hashes.Contains(x.HashChave!))
            .Select(x => new { x.HashChave, x.IdQuestor })
            .ToListAsync(cancellationToken);
        if (registros.Count != hashes.Length)
            throw new InvalidOperationException("Nem todos os registros enviados foram encontrados; retorno preservado para conferência.");

        var dataIntegracao = DateTime.Now;
        var atualizados = 0;
        foreach (var retorno in sucessos)
        {
            var hash = retorno.Origem.HashChave;
            var id = retorno.IdQuestor!;
            var registro = registros.Single(x => string.Equals(x.HashChave, hash, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(registro.IdQuestor) && registro.IdQuestor != id)
                throw new InvalidOperationException($"Registro {hash} já possui outra chave Questor; nenhuma chave será sobrescrita.");

            // A entidade é keyless; HASH_CHAVE tem índice único no banco.
            atualizados += await _context.AppTLancamentoContabils
                .Where(x => x.HashChave == hash && (x.IdQuestor == null || x.IdQuestor == "" || x.IdQuestor == id)
                    && (x.IntQuestor != true || x.IdQuestor == null || x.IdQuestor == "" || x.DtIntQuestor == null))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.IdQuestor, id)
                    .SetProperty(x => x.IntQuestor, true)
                    .SetProperty(x => x.DtIntQuestor, dataIntegracao), cancellationToken);
            var confirmado = await _context.AppTLancamentoContabils.AsNoTracking()
                .CountAsync(x => x.HashChave == hash && x.IdQuestor == id && x.IntQuestor == true && x.DtIntQuestor != null,
                    cancellationToken);
            if (confirmado != 1)
                throw new InvalidOperationException("A origem mudou durante a gravação; retorno preservado para conferência.");
        }
        await transaction.CommitAsync(cancellationToken);
        return atualizados;
    }
}
