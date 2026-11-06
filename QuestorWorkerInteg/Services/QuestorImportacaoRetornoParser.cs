using Newtonsoft.Json;
using QuestorWorkerInteg.DTOs;

namespace QuestorWorkerInteg.Services;

public static class QuestorImportacaoRetornoParser
{
    public static IReadOnlyList<LancamentoContabilRetornoDto> Processar(
        string responseBody,
        string dadosEnviados,
        LancamentoContabilCorrelacaoDto correlacao,
        string codigoEmpresaEsperado)
    {
        var response = JsonConvert.DeserializeObject<QuestorImportResponseDto>(responseBody);
        var modulos = response?.Resultados
            ?? throw new InvalidOperationException("O Questor não confirmou os resultados da importação; conferir o response salvo antes de qualquer reenvio.");
        var mestres = modulos.Where(x => x.DataModule == "TnCtbDMLctoCtb").ToArray();
        if (mestres.Length != 1 || mestres[0].Linhas == null || correlacao.Linhas.Count == 0)
        {
            throw new InvalidOperationException("Resposta sem um único resultado contábil válido.");
        }

        correlacao.ValidarDados(dadosEnviados);
        var origensPorLinha = correlacao.Linhas.ToDictionary(x => x.NumeroLinha);

        var dados = dadosEnviados.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        if (dados.Count(x => x.StartsWith("C;", StringComparison.Ordinal)) != correlacao.Linhas.Count)
        {
            throw new InvalidOperationException("A correlação não contém todas as linhas contábeis enviadas.");
        }

        var retornos = new Dictionary<int, LancamentoContabilRetornoDto>();
        foreach (var linha in mestres[0].Linhas!)
        {
            if (!int.TryParse(linha.Linha, out var numeroLinha) || !origensPorLinha.TryGetValue(numeroLinha, out var origem))
                throw new InvalidOperationException($"A linha {linha.Linha} não possui uma origem contábil no lote.");
            var possuiChave = linha.TryObterChaveContabil(out var empresa, out var idQuestor);
            if (possuiChave && empresa != codigoEmpresaEsperado)
            {
                throw new InvalidOperationException($"Linha {linha.Linha}: empresa retornada {empresa} difere da empresa configurada {codigoEmpresaEsperado}.");
            }

            if (!possuiChave && string.IsNullOrWhiteSpace(linha.Erro))
            {
                throw new InvalidOperationException($"Linha {linha.Linha}: retorno sem chave contábil e sem erro; resultado indeterminado.");
            }

            if (!retornos.TryAdd(origem.NumeroLinha, new LancamentoContabilRetornoDto
            {
                Origem = origem,
                CodigoEmpresa = possuiChave ? empresa : null,
                IdQuestor = possuiChave ? idQuestor : null,
                Erro = linha.Erro?.Trim()
            }))
            {
                throw new InvalidOperationException($"Linha {linha.Linha} duplicada no response do Questor.");
            }
        }

        if (retornos.Count != correlacao.Linhas.Count)
        {
            throw new InvalidOperationException("O Questor não retornou todas as linhas contábeis enviadas; conferir o response salvo.");
        }

        var detalhes = modulos.Where(x => x.DataModule == "TnCtbDMLctoGer").ToArray();
        if (detalhes.Length > 1)
        {
            throw new InvalidOperationException("Módulo de rateios duplicado no response.");
        }

        var detalhesRecebidos = new HashSet<int>();
        foreach (var detalhe in detalhes.SingleOrDefault()?.Linhas ?? new List<QuestorImportLineResultDto>())
        {
            if (!int.TryParse(detalhe.Linha, out var numero) || numero < 1 || numero > dados.Length
                || !dados[numero - 1].StartsWith("XX;", StringComparison.Ordinal) || !detalhesRecebidos.Add(numero))
            {
                throw new InvalidOperationException("Linha de rateio inesperada ou duplicada no response.");
            }

            var mestre = retornos.Values.Where(x => x.Origem.NumeroLinha < numero)
                .MaxBy(x => x.Origem.NumeroLinha)
                ?? throw new InvalidOperationException("Rateio retornado sem lançamento mestre.");
            if (!string.IsNullOrWhiteSpace(detalhe.Erro))
            {
                mestre.Erro = string.Join(Environment.NewLine,
                    new[] { mestre.Erro, $"Rateio, linha {numero}: {detalhe.Erro.Trim()}" }.Where(x => !string.IsNullOrWhiteSpace(x)));
            }
            else if (!detalhe.TryObterChaveContabil(out var empresaDetalhe, out var chaveDetalhe)
                || empresaDetalhe != mestre.CodigoEmpresa || chaveDetalhe != mestre.IdQuestor)
            {
                throw new InvalidOperationException($"Rateio, linha {numero}: chave não corresponde ao lançamento mestre.");
            }
        }

        // Uma chave mestre aceita com detalhe não confirmado exige conferência, nunca reenvio do mestre.
        foreach (var retorno in retornos.Values.Where(x => x.IdQuestor != null))
        {
            var proximoMestre = retornos.Keys.Where(x => x > retorno.Origem.NumeroLinha).DefaultIfEmpty(dados.Length + 1).Min();
            for (var numero = retorno.Origem.NumeroLinha + 1; numero < proximoMestre; numero++)
            {
                if (dados[numero - 1].StartsWith("XX;", StringComparison.Ordinal) && !detalhesRecebidos.Contains(numero))
                {
                    retorno.Erro = string.Join(Environment.NewLine,
                        new[] { retorno.Erro, $"Rateio, linha {numero}: sem confirmação no response." }.Where(x => !string.IsNullOrWhiteSpace(x)));
                }
            }
        }

        return retornos.Values.OrderBy(x => x.Origem.NumeroLinha).ToArray();
    }
}
