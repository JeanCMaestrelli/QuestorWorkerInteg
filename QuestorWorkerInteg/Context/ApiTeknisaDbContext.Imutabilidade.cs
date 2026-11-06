using Microsoft.EntityFrameworkCore;
using QuestorWorkerInteg.Models;

namespace QuestorWorkerInteg.Context;

public partial class ApiTeknisaDbContext
{
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ConferirControleImutavel();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ConferirControleImutavel();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ConferirControleImutavel()
    {
        foreach (var entry in ChangeTracker.Entries().Where(x => x.State == EntityState.Modified))
        {
            string[] campos = entry.Entity switch
            {
                IntegracaoLote => [nameof(IntegracaoLote.Tipo), nameof(IntegracaoLote.CodigoEmpresa)],
                IntegracaoItem => [nameof(IntegracaoItem.LoteId), nameof(IntegracaoItem.HashChave),
                    nameof(IntegracaoItem.NumeroLinha), nameof(IntegracaoItem.CdFilial),
                    nameof(IntegracaoItem.NrLancCont)],
                IntegracaoTentativa => [nameof(IntegracaoTentativa.LoteId), nameof(IntegracaoTentativa.Etapa),
                    nameof(IntegracaoTentativa.Requisicao)],
                _ => []
            };
            foreach (var campo in campos)
                if (entry.Property(campo).IsModified)
                    throw new InvalidOperationException($"O campo {campo} do controle já registrado é imutável.");

            if (entry.Entity is IntegracaoItem)
            {
                var chave = entry.Property(nameof(IntegracaoItem.IdQuestor));
                if (chave.IsModified && !string.IsNullOrWhiteSpace(chave.OriginalValue as string))
                    throw new InvalidOperationException("O ID_QUESTOR já registrado no item não pode ser substituído.");
            }
        }
    }
}
