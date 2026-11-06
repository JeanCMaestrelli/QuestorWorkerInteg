using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using QuestorWorkerInteg.Context;
using QuestorWorkerInteg.DTOs;
using QuestorWorkerInteg.Models;
using System.Globalization;

namespace QuestorWorkerInteg.Services;

public sealed class LancamentoContabilLayoutService
{
    private readonly ApiTeknisaDbContext _context;
    private readonly IConfiguration _configuration;

    public LancamentoContabilLayoutService(
        ApiTeknisaDbContext context,
        IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<LancamentoContabilLoteDto> PrepararLoteAsync(
        CancellationToken cancellationToken = default)
    {
        var limite = _configuration.GetValue<int>("LancamentosContabeis:LimiteLancamentosPorExecucao", 1);
        if (limite < 0)
        {
            throw new InvalidOperationException("LimiteLancamentosPorExecucao deve ser zero (sem limite) ou positivo.");
        }

        var lancamentos = await _context.AppTLancamentoContabils
            .AsNoTracking()
            .Where(x => x.ExcTeknisa == false && x.IntQuestor == false && x.DtLancCont >= DateOnly
            .FromDateTime(DateTime.ParseExact("30-12-2026", "dd-MM-yyyy", CultureInfo.InvariantCulture)))
            .ToListAsync(cancellationToken);

        var inconsistencias = new List<string>();
        var linhasDados = new List<string>();
        var lancamentosGerados = 0;
        var rateiosGerados = 0;
        var lancamentosIgnorados = 0;
        var itensControle = new List<IntegracaoItem>();
        void RegistrarItem(AppTLancamentoContabil registro, string status, int linha, string? erro = null)
        {
            itensControle.Add(new IntegracaoItem
            {
                HashChave = registro.HashChave ?? $"SEM_CHAVE_{Guid.NewGuid():N}",
                NumeroLinha = linha, CdFilial = registro.CdFilial, NrLancCont = registro.NrLancCont,
                IdQuestor = registro.IdQuestor, Status = status, Erro = erro
            });
        }


        var registrosComChave = lancamentos
            .Where(x => !string.IsNullOrWhiteSpace(x.CdFilial) && !string.IsNullOrWhiteSpace(x.NrLancCont))
            .ToList();

        foreach (var registro in lancamentos.Except(registrosComChave))
        {
            inconsistencias.Add($"Registro sem CdFilial ou NrLancCont (HashChave={registro.HashChave}).");
            lancamentosIgnorados++;
            RegistrarItem(registro, "INVALIDO", 0, "Registro sem CdFilial ou NrLancCont.");
        }

        var filiaisCodigos = registrosComChave.Select(x => x.CdFilial!).Distinct().ToArray();

        var lancamentosNumeros = registrosComChave.Select(x => x.NrLancCont!).Distinct().ToArray();

        var contasCodigos = registrosComChave
            .Select(x => x.CdContCtbl)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .Distinct()
            .ToArray();

        var historicosCodigos = registrosComChave
            .Select(x => x.CdHistPadr)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .Distinct()
            .ToArray();

        var filiais = await _context.AppVFilials.AsNoTracking()
            .Where(x => filiaisCodigos.Contains(x.CdFilial!))
            .ToListAsync(cancellationToken);

        var contas = await _context.AppVContaContabils.AsNoTracking()
            .Where(x => contasCodigos.Contains(x.CdContCtbl!))
            .ToListAsync(cancellationToken);

        var mapeamentos = await _context.AppQContaContabilMapeamentos.AsNoTracking()
            .Where(x => contasCodigos.Contains(x.CdContCtblTeknisa))
            .ToListAsync(cancellationToken);

        var historicos = await _context.AppVHistoricoPadraos.AsNoTracking()
            .Where(x => historicosCodigos.Contains(x.CdHistPadr!))
            .ToListAsync(cancellationToken);

        var rateios = await _context.AppTRateios.AsNoTracking()
            .Where(x => filiaisCodigos.Contains(x.CdFilial!) && lancamentosNumeros.Contains(x.NrLancCont!))
            .ToListAsync(cancellationToken);

        var centrosCodigos = rateios
            .Select(x => x.CdCentCusto)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .Distinct()
            .ToArray();

        var centros = await _context.AppVCentroCustos.AsNoTracking()
            .Where(x => centrosCodigos.Contains(x.CdCentCust!))
            .ToListAsync(cancellationToken);

        var filiaisPorCodigo = filiais
            .Where(x => !string.IsNullOrWhiteSpace(x.CdFilial))
            .GroupBy(x => x.CdFilial!)
            .ToDictionary(x => x.Key, x => x.First());

        var contasPorCodigo = contas
            .Where(x => !string.IsNullOrWhiteSpace(x.CdContCtbl))
            .GroupBy(x => x.CdContCtbl!)
            .ToDictionary(x => x.Key, x => x.First());

        var questorPorContaTeknisa = mapeamentos
            .Where(x => !string.IsNullOrWhiteSpace(x.CdContCtblTeknisa)
                && !string.IsNullOrWhiteSpace(x.ContactbQuestor))
            .ToDictionary(x => x.CdContCtblTeknisa, x => x.ContactbQuestor);

        var historicosPorCodigo = historicos
            .Where(x => !string.IsNullOrWhiteSpace(x.CdHistPadr))
            .GroupBy(x => x.CdHistPadr!)
            .ToDictionary(x => x.Key, x => x.First());

        var centrosPorCodigo = centros
            .Where(x => !string.IsNullOrWhiteSpace(x.CdCentCust))
            .GroupBy(x => x.CdCentCust!)
            .ToDictionary(x => x.Key, x => x.First());

        var hashesGerados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var registro in registrosComChave.OrderBy(x => x.DtLancCont)
            .ThenBy(x => x.CdFilial).ThenBy(x => x.NrLancCont).ThenBy(x => x.NrSeqLanc).ThenBy(x => x.HashChave))
        {
            var identificacao = $"Registro {registro.HashChave} ({registro.CdFilial}/{registro.NrLancCont}/{registro.NrSeqLanc})";
            void Ignorar(string motivo)
            {
                inconsistencias.Add($"{identificacao}: {motivo}");
                lancamentosIgnorados++;
                RegistrarItem(registro, "INVALIDO", 0, motivo);
            }

            var natureza = NormalizarNatureza(registro.IdTipoLanc);
            if (string.IsNullOrWhiteSpace(registro.HashChave) || hashesGerados.Contains(registro.HashChave))
            {
                Ignorar("HASH_CHAVE ausente ou repetido.");
                continue;
            }
            if (!string.IsNullOrWhiteSpace(registro.IdQuestor))
            {
                Ignorar("já possui ID_QUESTOR; conferir a integração antes de reenviar.");
                continue;
            }
            if (natureza == null || registro.DtLancCont == null || string.IsNullOrWhiteSpace(registro.CdContCtbl)
                || string.IsNullOrWhiteSpace(registro.CdHistPadr) || registro.VlLancamento == null || registro.VlLancamento == 0)
            {
                Ignorar("natureza, data, conta, histórico ou valor inválido.");
                continue;
            }
            if (!filiaisPorCodigo.TryGetValue(registro.CdFilial!, out var filial) || string.IsNullOrWhiteSpace(filial.NrCnpj))
            {
                Ignorar("filial ou CNPJ não encontrado em AppVFilial.");
                continue;
            }
            if (!questorPorContaTeknisa.TryGetValue(registro.CdContCtbl, out var contaQuestor))
            {
                Ignorar($"conta Teknisa {registro.CdContCtbl} sem de/para para o Questor.");
                continue;
            }

            var rateiosDaLinha = rateios.Where(x => x.CdFilial == registro.CdFilial && x.NrLancCont == registro.NrLancCont
                && NormalizarNatureza(x.IdTipoLanc) == natureza
                && (string.IsNullOrWhiteSpace(natureza == "D" ? x.ContaDebico : x.ContaCredito)
                    || (natureza == "D" ? x.ContaDebico : x.ContaCredito) == registro.CdContCtbl)).ToList();

            if (rateiosDaLinha.Count > 0)
            {
                var origensDaMesmaConta = registrosComChave.Count(x => x.CdFilial == registro.CdFilial
                    && x.NrLancCont == registro.NrLancCont && NormalizarNatureza(x.IdTipoLanc) == natureza
                    && x.CdContCtbl == registro.CdContCtbl);

                var rateioSemContaAmbiguo = rateiosDaLinha.Any(x => string.IsNullOrWhiteSpace(natureza == "D" ? x.ContaDebico : x.ContaCredito))
                    && registrosComChave.Count(x => x.CdFilial == registro.CdFilial && x.NrLancCont == registro.NrLancCont
                        && NormalizarNatureza(x.IdTipoLanc) == natureza) > 1;

                if (origensDaMesmaConta > 1 || rateioSemContaAmbiguo)
                {
                    Ignorar("rateio não identifica unicamente o registro de origem; conferir a chave do rateio.");
                    continue;
                }
                if (rateiosDaLinha.Any(x => string.IsNullOrWhiteSpace(x.CdCentCusto)
                    || !centrosPorCodigo.ContainsKey(x.CdCentCusto) || x.VlRateio == null))
                {
                    Ignorar("centro de custo não encontrado ou valor do rateio ausente.");
                    continue;
                }
                if (decimal.Round(rateiosDaLinha.Sum(x => Math.Abs(x.VlRateio!.Value)), 2, MidpointRounding.AwayFromZero)
                    != decimal.Round(Math.Abs(registro.VlLancamento.Value), 2, MidpointRounding.AwayFromZero))
                {
                    Ignorar("rateios não fecham com o valor do registro.");
                    continue;
                }
            }

            contasPorCodigo.TryGetValue(registro.CdContCtbl, out var conta);

            historicosPorCodigo.TryGetValue(registro.CdHistPadr, out var historico);

            var template = historico?.DsHistPadr ?? string.Empty;

            var complemento = template.Contains("[DICTEXTO]", StringComparison.OrdinalIgnoreCase)
                ? ReplaceIgnoreCase(template, "[DICTEXTO]", registro.DsHistLanc ?? string.Empty)
                : registro.DsHistLanc ?? string.Empty;

            var linhaContabil = MontarLinhaContabil(filial.NrCnpj, registro.DtLancCont.Value, registro.CdDocuCont,
                natureza == "D" ? PrefixarQuestor(contaQuestor) : string.Empty,
                natureza == "D" ? conta?.NmContCtbl : null,
                natureza == "C" ? PrefixarQuestor(contaQuestor) : string.Empty,
                natureza == "C" ? conta?.NmContCtbl : null,
                Math.Abs(registro.VlLancamento.Value), PrefixarQuestor(registro.CdHistPadr), complemento);

            RegistrarItem(registro, "PENDENTE", linhasDados.Count + 1);
            linhasDados.Add(linhaContabil);

            foreach (var rateio in rateiosDaLinha)
            {
                linhasDados.Add(MontarLinhaRateio(natureza, rateio.CdCentCusto!, Math.Abs(rateio.VlRateio!.Value)));
                rateiosGerados++;
            }

            hashesGerados.Add(registro.HashChave);

            lancamentosGerados++;

            if (limite > 0 && lancamentosGerados >= limite) break;
        }

        var diretorioNliConfigurado = _configuration["LancamentosContabeis:DiretorioNli"] ?? "NLI";

        var diretorioNli = Path.IsPathRooted(diretorioNliConfigurado)
            ? diretorioNliConfigurado
            : Path.Combine(AppContext.BaseDirectory, diretorioNliConfigurado);

        var caminhoLayoutContabil = Path.Combine(diretorioNli, "C_LctoCtb.nli");

        var caminhoLayoutRateio = Path.Combine(diretorioNli, "XX_LctoGer.nli");

        if (!File.Exists(caminhoLayoutContabil) || !File.Exists(caminhoLayoutRateio))
        {
            throw new FileNotFoundException(
                $"Arquivos de leiaute NLI não encontrados em '{diretorioNli}'. Esperados: C_LctoCtb.nli e XX_LctoGer.nli.");
        }

        var conteudoLayoutContabil = await File.ReadAllTextAsync(caminhoLayoutContabil, cancellationToken);

        var conteudoLayoutRateio = await File.ReadAllTextAsync(caminhoLayoutRateio, cancellationToken);

        var dados = linhasDados.Count == 0 ? string.Empty : string.Join("\r\n", linhasDados) + "\r\n";

        var bodyImportacao = new
        {
            leiautes = new[]
            {
                new { nome = "C_LctoCtb.nli", arquivo = conteudoLayoutContabil },
                new { nome = "XX_LctoGer.nli", arquivo = conteudoLayoutRateio }
            },
            filtro = "",
            dados,
            podealterardados = false,
            executarvalidacaofinal = false
        };

        var jsonBodyImportacao = JsonConvert.SerializeObject(bodyImportacao, Formatting.Indented);

        var validacaoJson = JsonConvert.SerializeObject(new
        {
            geradoEm = DateTime.Now, limiteLancamentosPorExecucao = limite,
            totalLancamentos = lancamentosGerados + inconsistencias.Count,
            lancamentosGerados, rateiosGerados, lancamentosIgnorados, inconsistencias
        }, Formatting.Indented);

        return new LancamentoContabilLoteDto(lancamentosGerados, rateiosGerados, inconsistencias.Count)
        {
            BodyImportacaoJson = jsonBodyImportacao,
            ValidacaoJson = validacaoJson,
            ItensControle = itensControle
        };
    }

    private static string MontarLinhaContabil(
        string cnpj,
        DateOnly data,
        string? numeroDocumento,
        string contaDebito,
        string? descricaoDebito,
        string contaCredito,
        string? descricaoCredito,
        decimal valor,
        string historico,
        string complemento)
    {
        var campos = new[]
        {
            "C",
            Aspas(cnpj),
            data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            string.Empty,
            Aspas(numeroDocumento ?? string.Empty),
            contaDebito,
            Aspas(descricaoDebito ?? string.Empty),
            contaCredito,
            Aspas(descricaoCredito ?? string.Empty),
            FormatarDecimal(valor),
            Aspas(historico),
            Aspas(complemento)
        };

        // O layout permite omitir as colunas 13 a 25; o delimitador final segue o exemplo da documentação.
        return string.Join(';', campos) + ";;";
    }

    private static string MontarLinhaRateio(string natureza, string codigoCentroCusto, decimal valor)
        => $"XX;{natureza};{Aspas(codigoCentroCusto)};{FormatarDecimal(valor)};";

    private static string Aspas(string valor)
        => $"\"{valor.Replace("\r\n", " ", StringComparison.Ordinal).Replace('\r', ' ').Replace('\n', ' ').Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    private static string FormatarDecimal(decimal valor)
        => Math.Round(valor, 2, MidpointRounding.AwayFromZero)
            .ToString("0.00", CultureInfo.InvariantCulture)
            .Replace('.', ',');

    private static string PrefixarQuestor(string codigo)
        => codigo.StartsWith('Q') ? codigo : $"Q{codigo}";

    private static string? NormalizarNatureza(string? valor)
    {
        var natureza = valor?.Trim().ToUpperInvariant();
        return natureza is "D" or "C" ? natureza : null;
    }

    private static string ReplaceIgnoreCase(string texto, string busca, string substituto)
    {
        var posicao = texto.IndexOf(busca, StringComparison.OrdinalIgnoreCase);
        return posicao < 0 ? texto : texto.Remove(posicao, busca.Length).Insert(posicao, substituto);
    }
}
