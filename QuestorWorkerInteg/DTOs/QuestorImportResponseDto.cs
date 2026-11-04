using Newtonsoft.Json;

namespace QuestorWorkerInteg.DTOs;

public sealed class QuestorImportResponseDto
{
    [JsonProperty("resultados")]
    public List<QuestorImportResultDto>? Resultados { get; set; }
}

public sealed class QuestorImportResultDto
{
    [JsonProperty("datamodule")]
    public string? DataModule { get; set; }

    [JsonProperty("linhas")]
    public List<QuestorImportLineResultDto>? Linhas { get; set; }
}

public sealed class QuestorImportLineResultDto
{
    [JsonProperty("linha")]
    public string? Linha { get; set; }

    [JsonProperty("erro")]
    public string? Erro { get; set; }

    [JsonProperty("chave")]
    public string? Chave { get; set; }

    public bool TryObterChaveContabil(out string codigoEmpresa, out string chaveLancamento)
    {
        codigoEmpresa = string.Empty;
        chaveLancamento = string.Empty;
        if (string.IsNullOrWhiteSpace(Chave))
        {
            return false;
        }

        var campos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var campo in Chave.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var partes = campo.Split(':', 2, StringSplitOptions.TrimEntries);
            if (partes.Length != 2 || !campos.TryAdd(partes[0], partes[1]))
            {
                return false;
            }
        }

        if (!campos.TryGetValue("codigoempresa", out var empresa)
            || !campos.TryGetValue("chavelctoctb", out var lancamento)
            || string.IsNullOrWhiteSpace(empresa)
            || string.IsNullOrWhiteSpace(lancamento)
            || !empresa.All(char.IsAsciiDigit)
            || !lancamento.All(char.IsAsciiDigit))
        {
            return false;
        }

        codigoEmpresa = empresa;
        chaveLancamento = lancamento;
        return true;
    }
}
