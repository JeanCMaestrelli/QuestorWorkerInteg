using System.Globalization;
using Newtonsoft.Json.Linq;
using QuestorWorkerInteg.DTOs;
using QuestorWorkerInteg.Models;

namespace QuestorWorkerInteg.Services;

public static class IntegracaoVinculos
{
    public static JObject MontarParametrosExclusao(ExclusaoLancamentoContabilDto origem)
    {
        if (string.IsNullOrWhiteSpace(origem.HashChave) || origem.CodigoEmpresa <= 0
            || origem.DataLancamento == default || !long.TryParse(origem.IdQuestor, NumberStyles.None, CultureInfo.InvariantCulture, out var chave)
            || chave <= 0)
            throw new InvalidOperationException("Exclusão exige HASH_CHAVE, empresa, data e ID_QUESTOR numérico válidos.");
        var data = origem.DataLancamento.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        return new JObject
        {
            ["PCODIGOEMPRESA"] = origem.CodigoEmpresa,
            ["PDATAINICIAL"] = data,
            ["PDATAFINAL"] = data,
            ["PCHAVEINICIAL"] = chave,
            ["PCHAVEFINAL"] = chave,
            ["PORIGEMLCTO"] = "QS"
        };
    }

    public static LancamentoContabilCorrelacaoDto ObterImportacao(
        IntegracaoLote lote, IntegracaoTentativa tentativa, string dados)
    {
        if (lote.Id <= 0 || tentativa.LoteId != lote.Id || lote.Tipo != "IMPORTACAO")
            throw new InvalidOperationException("Tentativa não corresponde ao lote de importação.");
        var linhas = dados.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var itens = lote.Itens.Where(x => x.NumeroLinha > 0).OrderBy(x => x.NumeroLinha).ToArray();
        if (itens.Length != lote.Lancamentos || itens.Any(x => x.LoteId != lote.Id))
            throw new InvalidOperationException("Itens não correspondem aos lançamentos do lote.");

        var correlacao = new LancamentoContabilCorrelacaoDto();
        foreach (var item in itens)
        {
            if (item.NumeroLinha > linhas.Length || string.IsNullOrWhiteSpace(item.CdFilial)
                || string.IsNullOrWhiteSpace(item.NrLancCont))
                throw new InvalidOperationException("Item sem linha ou identificação válida no lote.");
            correlacao.Linhas.Add(new LancamentoContabilLinhaOrigemDto
            {
                NumeroLinha = item.NumeroLinha, HashChave = item.HashChave,
                CdFilial = item.CdFilial, NrLancCont = item.NrLancCont,
                LinhaDados = linhas[item.NumeroLinha - 1]
            });
        }
        correlacao.ValidarDados(dados);
        return correlacao;
    }

    public static ExclusaoLancamentoContabilDto ObterExclusao(IntegracaoLote lote)
    {
        var item = lote.Itens.Single();
        var tentativa = lote.Tentativas.Single(x => x.Etapa == "SOLICITACAO");
        if (lote.Id <= 0 || lote.Tipo != "EXCLUSAO" || item.LoteId != lote.Id || tentativa.LoteId != lote.Id)
            throw new InvalidOperationException("Item ou tentativa não corresponde ao lote de exclusão.");
        var request = JObject.Parse(tentativa.Requisicao);
        if (!int.TryParse(lote.CodigoEmpresa, NumberStyles.None, CultureInfo.InvariantCulture, out var empresa)
            || !DateOnly.TryParseExact(request["PDATAINICIAL"]?.Value<string>(), "dd/MM/yyyy",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
            throw new InvalidOperationException("Empresa ou data inválida na exclusão registrada.");
        var origem = new ExclusaoLancamentoContabilDto
        {
            HashChave = item.HashChave, IdQuestor = item.IdQuestor ?? string.Empty,
            CodigoEmpresa = empresa, DataLancamento = data
        };
        // A data é a da requisição salva, nunca uma nova leitura da origem.
        if (!JToken.DeepEquals(request, MontarParametrosExclusao(origem)))
            throw new InvalidOperationException("Filtros salvos não correspondem ao item e à empresa do lote.");
        return origem;
    }
}
