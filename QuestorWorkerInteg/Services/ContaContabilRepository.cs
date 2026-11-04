using Microsoft.EntityFrameworkCore;
using QuestorWorkerInteg.Context;
using QuestorWorkerInteg.Models;

namespace QuestorWorkerInteg.Services
{
    public class ContaContabilRepository
    {
        private readonly ApiTeknisaDbContext _context;

        public ContaContabilRepository(ApiTeknisaDbContext context)
        {
            _context = context;
        }

        public void Add(AppQContaContabil conta)
        {
            _context.AppQContaContabils.Add(conta);
        }

        public async Task<AppQContaContabil?> FindAsync(string codigoEmpresa, string contactb)
        {
            return await _context.AppQContaContabils.SingleOrDefaultAsync(x =>
                x.CodigoEmpresa == codigoEmpresa && x.Contactb == contactb);
        }

        public bool UpdateIfChanged(AppQContaContabil existing, AppQContaContabil incoming)
        {
            if (!HasApiDataChanged(existing, incoming))
            {
                return false;
            }

            UpdateApiFields(existing, incoming);
            existing.DataAtualizacao = DateTime.Now;
            return true;
        }

        private static bool HasApiDataChanged(AppQContaContabil existing, AppQContaContabil incoming)
        {
            return !string.Equals(existing.TipoConta, incoming.TipoConta, StringComparison.Ordinal)
                || !string.Equals(existing.ClassifConta, incoming.ClassifConta, StringComparison.Ordinal)
                || !string.Equals(existing.DescrConta, incoming.DescrConta, StringComparison.Ordinal)
                || !string.Equals(existing.ApelidoConta, incoming.ApelidoConta, StringComparison.Ordinal)
                || !string.Equals(existing.ContaImob, incoming.ContaImob, StringComparison.Ordinal)
                || !string.Equals(existing.TipoControleContabil, incoming.TipoControleContabil, StringComparison.Ordinal)
                || !string.Equals(existing.DescrContaAux, incoming.DescrContaAux, StringComparison.Ordinal)
                || !string.Equals(existing.TipoContaAux, incoming.TipoContaAux, StringComparison.Ordinal)
                || !string.Equals(existing.InscrFederal, incoming.InscrFederal, StringComparison.Ordinal)
                || !string.Equals(existing.DescrContaCliFor, incoming.DescrContaCliFor, StringComparison.Ordinal);
        }

        private static void UpdateApiFields(AppQContaContabil existing, AppQContaContabil incoming)
        {
            existing.TipoConta = incoming.TipoConta;
            existing.ClassifConta = incoming.ClassifConta;
            existing.DescrConta = incoming.DescrConta;
            existing.ApelidoConta = incoming.ApelidoConta;
            existing.ContaImob = incoming.ContaImob;
            existing.TipoControleContabil = incoming.TipoControleContabil;
            existing.DescrContaAux = incoming.DescrContaAux;
            existing.TipoContaAux = incoming.TipoContaAux;
            existing.InscrFederal = incoming.InscrFederal;
            existing.DescrContaCliFor = incoming.DescrContaCliFor;
        }

        public Task SaveChangesAsync()
        {
            return _context.SaveChangesAsync();
        }
    }
}
