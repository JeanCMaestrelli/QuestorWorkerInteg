using Newtonsoft.Json.Linq;
using System.Text.RegularExpressions;

namespace QuestorWorkerInteg.Services;

public static class QuestorExclusaoRetornoParser
{
    public static JObject Ler(string conteudo) => JObject.Parse(conteudo);

    public static JArray? ObterConfirmacao(JObject resposta)
    {
        if (resposta["dialogs"] is not JArray dialogs || dialogs.Count == 0) return null;

        if (dialogs.Count != 1 || dialogs[0] is not JObject dialog
            || dialog["Name"]?.Value<string>() != "MESSAGE_2D76"
            || dialog["Tipo"]?.Value<string>() is not ("mtConfirmation" or "nmtConfirmation")
            || dialog["Options"] is not JArray options || options.Count != 2
            || !string.Equals(options[0]?.Value<string>(), "SIM", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(options[1]?.Value<string>(), "NÃO", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Diálogo de exclusão diferente do documentado; confirmação automática bloqueada.");

        var confirmacao = (JArray)dialogs.DeepClone();
        confirmacao[0]["Resposta"] = "0";
        return confirmacao;
    }

    public static int? ObterQuantidadeExcluida(JObject resposta)
    {
        if (resposta["dialogs"] is JArray { Count: > 0 }) return null;
        if (!string.IsNullOrWhiteSpace(resposta["Error"]?.ToString())) return null;

        var mensagens = resposta.SelectTokens("$..MsgLista.Items")
            .OfType<JArray>().SelectMany(x => x.Descendants().OfType<JValue>())
            .Where(x => x.Type == JTokenType.String).Select(x => x.Value<string>() ?? string.Empty).ToArray();
        if (!mensagens.Any(x => x.Trim() == "Limpeza concluída com sucesso!")) return null;

        var quantidades = mensagens.Select(x => Regex.Match(x.Trim(), @"^Foram excluídos (\d+) lançamentos?\.$"))
            .Where(x => x.Success).Select(x => int.TryParse(x.Groups[1].Value, out var n) ? n : -1).ToArray();
        return quantidades.Length == 1 && quantidades[0] >= 0 ? quantidades[0] : null;
    }
}
