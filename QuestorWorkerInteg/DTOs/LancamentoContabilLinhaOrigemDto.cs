using System.Security.Cryptography;
using System.Text;

namespace QuestorWorkerInteg.DTOs;

public sealed class LancamentoContabilLinhaOrigemDto
{
    public int NumeroLinha { get; set; }
    public string CdFilial { get; set; } = string.Empty;
    public string NrLancCont { get; set; } = string.Empty;
    public string LinhaDados { get; set; } = string.Empty;
    public string HashChave { get; set; } = string.Empty;
}

public sealed class LancamentoContabilCorrelacaoDto
{
    public string HashDadosSha256 { get; set; } = string.Empty;
    public List<LancamentoContabilLinhaOrigemDto> Linhas { get; set; } = new();

    public LancamentoContabilLinhaOrigemDto ObterOrigem(string dadosEnviados, string? numeroLinha)
    {
        ValidarDados(dadosEnviados);
        if (!int.TryParse(numeroLinha, out var numero) || numero < 1)
        {
            throw new InvalidOperationException("O Questor retornou um número de linha inválido.");
        }

        return Linhas.SingleOrDefault(x => x.NumeroLinha == numero)
            ?? throw new InvalidOperationException($"A linha {numero} não possui uma origem contábil na correlação.");
    }

    public void ValidarDados(string dadosEnviados)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dadosEnviados)));
        if (!string.Equals(hash, HashDadosSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("O conteúdo enviado difere do arquivo de correlação; não é possível associar as linhas com segurança.");
        }

        if (Linhas.Any(x => string.IsNullOrWhiteSpace(x.HashChave))
            || Linhas.Select(x => x.HashChave).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Linhas.Count
            || Linhas.Select(x => x.NumeroLinha).Distinct().Count() != Linhas.Count)
        {
            throw new InvalidOperationException("A correlação deve conter exatamente um HASH_CHAVE único por linha contábil.");
        }

        var linhas = dadosEnviados.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        if (linhas.Count(x => x.StartsWith("C;", StringComparison.Ordinal)) != Linhas.Count)
        {
            throw new InvalidOperationException("A correlação não contém todas as linhas contábeis enviadas.");
        }

        foreach (var origem in Linhas)
        {
            if (origem.NumeroLinha < 1 || origem.NumeroLinha > linhas.Length
                || !origem.LinhaDados.StartsWith("C;", StringComparison.Ordinal)
                || !string.Equals(linhas[origem.NumeroLinha - 1], origem.LinhaDados, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("A linha contábil não corresponde à origem registrada.");
            }
        }
    }
}
