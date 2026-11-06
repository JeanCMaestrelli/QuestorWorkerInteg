using QuestorWorkerInteg.Models;
using System.Text.RegularExpressions;

namespace QuestorWorkerInteg.Services;

public sealed class IntegracaoLoteException : Exception
{
    public long LoteId { get; }
    public string Tipo { get; }

    public IntegracaoLoteException(IntegracaoLote lote, Exception causa)
        : base(Resumir(lote, causa), causa)
    {
        LoteId = lote.Id;
        Tipo = lote.Tipo;
    }

    private static string Resumir(IntegracaoLote lote, Exception causa)
    {
        if (IntegracaoContingenciaService.EhFalhaBanco(causa))
            return UmaLinha(causa.GetBaseException().Message);

        var grupos = lote.Itens
            .Where(x => (x.Status is "RECUSADO" or "INTERVENCAO") && !string.IsNullOrWhiteSpace(x.Erro))
            .GroupBy(x => UmaLinha(x.Erro!))
            .ToArray();

        if (grupos.Length == 0) return UmaLinha(causa.GetBaseException().Message);

        var motivos = grupos.Take(5).Select(grupo =>
        {
            var numeros = grupo.Select(x => x.NumeroLinha).Distinct().OrderBy(x => x).ToArray();
            var linhas = string.Join(", ", numeros.Take(10));
            if (numeros.Length > 10) linhas += $" e mais {numeros.Length - 10}";
            var rotulo = numeros.Length == 1 ? "Linha" : "Linhas";
            return $"{rotulo} {linhas}: {grupo.Key}";
        });

        var resumo = string.Join(" | ", motivos);
        if (grupos.Length > 5) resumo += $" | Outros {grupos.Length - 5} motivos registrados no banco.";
        return resumo;
    }

    private static string UmaLinha(string mensagem) => Regex.Replace(mensagem, @"\s+", " ").Trim();
}
