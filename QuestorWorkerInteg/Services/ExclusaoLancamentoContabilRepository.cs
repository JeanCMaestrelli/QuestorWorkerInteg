using Microsoft.EntityFrameworkCore;
using QuestorWorkerInteg.Context;
using QuestorWorkerInteg.DTOs;

namespace QuestorWorkerInteg.Services;

public sealed class ExclusaoLancamentoContabilRepository : IExclusaoLancamentoContabilRepository
{
    private readonly ApiTeknisaDbContext _context;

    public ExclusaoLancamentoContabilRepository(ApiTeknisaDbContext context) => _context = context;

    public async Task<IReadOnlyList<ExclusaoLancamentoContabilDto>> BuscarPendentesAsync(
        int codigoEmpresa, int limite, CancellationToken cancellationToken)
    {
        if (codigoEmpresa <= 0 || limite < 0) throw new ArgumentException("Empresa ou limite de exclusão inválidos.");

        var query = _context.AppTLancamentoContabils.AsNoTracking()
            .Where(x => x.ExcTeknisa == true && x.IntQuestor == true && x.ExcQuestor == false)
            .OrderBy(x => x.DtExcTeknisa).ThenBy(x => x.HashChave).AsQueryable();
        if (limite > 0) query = query.Take(limite);

        // Dados obrigatórios são validados antes da API; não omitir silenciosamente uma origem inválida.
        var registros = await query.Select(x => new { x.HashChave, x.IdQuestor, x.DtLancCont }).ToListAsync(cancellationToken);
        return registros.Select(x => new ExclusaoLancamentoContabilDto
        {
            HashChave = x.HashChave ?? string.Empty,
            IdQuestor = x.IdQuestor ?? string.Empty,
            DataLancamento = x.DtLancCont ?? default,
            CodigoEmpresa = codigoEmpresa
        }).ToArray();
    }

    public async Task ValidarExclusaoAsync(ExclusaoLancamentoContabilDto origem, CancellationToken cancellationToken)
    {
        var registro = await _context.AppTLancamentoContabils.AsNoTracking()
            .SingleOrDefaultAsync(x => x.HashChave == origem.HashChave, cancellationToken);

        if (registro == null || registro.ExcTeknisa != true || registro.IntQuestor != true
            || registro.ExcQuestor != false || registro.IdQuestor != origem.IdQuestor
            || registro.DtLancCont != origem.DataLancamento)
            throw new InvalidOperationException("A origem da exclusão mudou, não foi integrada ou já foi excluída; confira o HASH_CHAVE.");

        // Há testes antigos com mais de uma origem para a mesma chave; não excluir uma chave compartilhada.
        if (await _context.AppTLancamentoContabils.AsNoTracking().AnyAsync(
            x => x.IdQuestor == origem.IdQuestor && x.HashChave != origem.HashChave, cancellationToken))
            throw new InvalidOperationException($"A chave Questor {origem.IdQuestor} está vinculada a mais de uma origem; conferir antes de excluir.");
    }

    public async Task RegistrarExclusaoAsync(ExclusaoLancamentoContabilDto origem, CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        // Mantém o identificador e os dados da integração. Reprocessar o mesmo retorno preserva a data de exclusão.
        await _context.AppTLancamentoContabils
            .Where(x => x.HashChave == origem.HashChave && x.IdQuestor == origem.IdQuestor && x.IntQuestor == true
                && (x.ExcQuestor != true || x.DtExcQuestor == null))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.ExcQuestor, true)
                .SetProperty(x => x.DtExcQuestor, DateTime.Now), cancellationToken);

        var confirmado = await _context.AppTLancamentoContabils.AsNoTracking().CountAsync(
            x => x.HashChave == origem.HashChave && x.IdQuestor == origem.IdQuestor && x.IntQuestor == true
                && x.ExcQuestor == true && x.DtExcQuestor != null, cancellationToken);
        if (confirmado != 1)
            throw new InvalidOperationException("Não foi possível confirmar a exclusão na origem; retorno preservado para retomada.");
        await transaction.CommitAsync(cancellationToken);
    }
}
