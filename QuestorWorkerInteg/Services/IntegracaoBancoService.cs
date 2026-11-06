using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using QuestorWorkerInteg.DTOs;
using QuestorWorkerInteg.Models;
using QuestorWorkerInteg.QuestorAPI;

namespace QuestorWorkerInteg.Services;

public sealed class IntegracaoBancoService
{
    private readonly IntegracaoControleRepository _controle;
    private readonly IntegracaoContingenciaService _contingencia;
    private readonly ILancamentoContabilRepository _importacao;
    private readonly IExclusaoLancamentoContabilRepository _exclusao;
    private readonly ApiMethods _api;
    private readonly ILogger<IntegracaoBancoService> _logger;

    public IntegracaoBancoService(IntegracaoControleRepository controle, IntegracaoContingenciaService contingencia,
        ILancamentoContabilRepository importacao, IExclusaoLancamentoContabilRepository exclusao,
        ApiMethods api, ILogger<IntegracaoBancoService> logger)
    {
        _controle = controle; _contingencia = contingencia; _importacao = importacao;
        _exclusao = exclusao; _api = api; _logger = logger;
    }

    public async Task ImportarAsync(LancamentoContabilLayoutService layout, string empresa, CancellationToken ct)
    {
        await using var bloqueio = await _controle.BloquearAsync(empresa, ct);
        await _contingencia.RecuperarAsync(empresa, ct);
        var lote = await _controle.BuscarPendenteAsync("IMPORTACAO", empresa, ct);
        if (lote == null)
        {
            var resultado = await layout.PrepararLoteAsync(ct);
            _logger.LogInformation("Lote preparado: {Lancamentos} lançamentos, {Rateios} rateios, {Inconsistencias} inconsistências.",
                resultado.LancamentosGerados, resultado.RateiosGerados, resultado.Inconsistencias);
            lote = new IntegracaoLote
            {
                Tipo = "IMPORTACAO", CodigoEmpresa = empresa,
                ValidacaoJson = resultado.ValidacaoJson, Lancamentos = resultado.LancamentosGerados,
                Rateios = resultado.RateiosGerados, Inconsistencias = resultado.Inconsistencias,
                Itens = resultado.ItensControle,
                Status = resultado.LancamentosGerados == 0 ? "SEM_REGISTROS_APTOS" : "PREPARADO",
                Finalizado = resultado.LancamentosGerados == 0,
                FinalizadoEm = resultado.LancamentosGerados == 0 ? DateTime.Now : null
            };
            if (!lote.Finalizado) lote.Tentativas.Add(new IntegracaoTentativa { Etapa = "IMPORTACAO", Requisicao = resultado.BodyImportacaoJson });
            await _controle.CriarAsync(lote, ct);
        }
        if (!lote.Finalizado) await ProcessarAsync(lote, ct);
    }

    public async Task ExcluirAsync(int empresa, int limite, CancellationToken ct)
    {
        if (empresa <= 0 || limite < 0) throw new InvalidOperationException("Empresa ou limite de exclusão inválidos.");
        var codigo = empresa.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await using var bloqueio = await _controle.BloquearAsync(codigo, ct);
        await _contingencia.RecuperarAsync(codigo, ct);
        var pendente = await _controle.BuscarPendenteAsync("EXCLUSAO", codigo, ct);
        if (pendente != null)
        {
            await ProcessarAsync(pendente, ct);
            return;
        }
        var origens = await _exclusao.BuscarPendentesAsync(empresa, limite, ct);
        _logger.LogInformation("Exclusões selecionadas: {Quantidade}.", origens.Count);
        foreach (var origem in origens)
        {
            ct.ThrowIfCancellationRequested();
            var requisicao = IntegracaoVinculos.MontarParametrosExclusao(origem).ToString(Formatting.Indented);
            var lote = new IntegracaoLote
            {
                Tipo = "EXCLUSAO", CodigoEmpresa = codigo, Lancamentos = 1,
                Itens = new() { new IntegracaoItem { HashChave = origem.HashChave, IdQuestor = origem.IdQuestor,
                    NumeroLinha = 1 } },
                Tentativas = new() { new IntegracaoTentativa { Etapa = "SOLICITACAO", Requisicao = requisicao } }
            };
            await _controle.CriarAsync(lote, ct);
            await ProcessarAsync(lote, ct);
        }
    }

    private async Task ProcessarAsync(IntegracaoLote lote, CancellationToken ct)
    {
        try
        {
            if (lote.Tipo == "IMPORTACAO") await ProcessarImportacaoAsync(lote, ct);
            else if (lote.Tipo == "EXCLUSAO") await ProcessarExclusaoAsync(lote, ct);
            else throw new InvalidOperationException("Tipo de lote inválido.");
        }
        catch (Exception ex)
        {
            var ultimaResposta = lote.Tentativas.Where(x => x.Resposta != null).OrderBy(x => x.CriadoEm).LastOrDefault();
            var preservada = false;
            var erroSalvo = false;
            if (IntegracaoContingenciaService.EhFalhaBanco(ex) && ultimaResposta != null)
            {
                await _contingencia.PreservarAsync(lote, ultimaResposta);
                preservada = true;
            }
            else if (!(ex is OperationCanceledException && ct.IsCancellationRequested)
                && (IntegracaoContingenciaService.EhFalhaBanco(ex)
                    || lote.Tentativas.Any(x => x.Status == "ENVIANDO" && x.Resposta == null)))
            {
                await _contingencia.RegistrarErroAsync(lote.Tipo, ex, lote.Id);
                erroSalvo = true;
            }
            if (!lote.Finalizado)
            {
                lote.Status = IntegracaoContingenciaService.EhFalhaBanco(ex) ? "PENDENTE_BANCO"
                    : lote.Tentativas.Any(x => x.Status == "ENVIANDO" && x.Resposta == null) ? "RESULTADO_INCERTO" : "INTERVENCAO";
                lote.Erro = ex.GetBaseException().Message;
                try { await _controle.SalvarResultadoAsync(lote, CancellationToken.None); }
                catch (Exception falha) when (IntegracaoContingenciaService.EhFalhaBanco(falha))
                {
                    if (!preservada && ultimaResposta != null) await _contingencia.PreservarAsync(lote, ultimaResposta);
                    else if (!erroSalvo && ultimaResposta == null) await _contingencia.RegistrarErroAsync(lote.Tipo, falha, lote.Id);
                    _logger.LogError("Não foi possível registrar o estado do lote {Lote} no banco: {Erro}.", lote.Id, falha.GetBaseException().Message);
                }
            }
            if (ex is OperationCanceledException && ct.IsCancellationRequested) throw;
            // O agendador registra uma única mensagem; a causa original permanece na exceção.
            throw new IntegracaoLoteException(lote, ex);
        }
    }

    private async Task<IntegracaoRespostaDto> ObterRespostaAsync(
        IntegracaoLote lote, IntegracaoTentativa tentativa, Func<Task> validar, CancellationToken ct)
    {
        if (tentativa.Resposta != null)
            return new IntegracaoRespostaDto(tentativa.HttpStatusCode
                ?? throw new InvalidOperationException("Retorno sem HTTP registrado."), tentativa.SessaoExpirada, tentativa.Resposta);
        if (tentativa.Status != "PREPARADO")
            throw new InvalidOperationException($"Tentativa {tentativa.Id} sem resposta confirmada. Conferir o Questor; não haverá reenvio automático.");
        try { await validar(); }
        catch (InvalidOperationException ex)
        {
            await FinalizarAsync(lote, "CANCELADO_ANTES_ENVIO", ex.Message, ct);
            throw;
        }

        // Sem confirmação desta gravação, nenhuma chamada à API é feita.
        await _controle.MarcarEnvioAsync(tentativa.Id, ct);
        tentativa.Status = "ENVIANDO";
        lote.Status = "ENVIANDO";
        var resposta = await _api.EnviarOperacaoControladaAsync(lote.Tipo, tentativa.Requisicao, ct);
        tentativa.Resposta = resposta.Conteudo; tentativa.HttpStatusCode = resposta.HttpStatusCode;
        tentativa.SessaoExpirada = resposta.SessaoExpirada;
        // Atualiza a cópia em memória primeiro para poder preservar o retorno se o banco falhar.
        await _controle.SalvarRespostaAsync(tentativa.Id, resposta, CancellationToken.None);
        tentativa.Status = "RESPOSTA_RECEBIDA";
        return resposta;
    }

    private async Task ProcessarImportacaoAsync(IntegracaoLote lote, CancellationToken ct)
    {
        var tentativa = lote.Tentativas.Single(x => x.Etapa == "IMPORTACAO");
        var dados = JObject.Parse(tentativa.Requisicao)["dados"]?.Value<string>()
            ?? throw new InvalidOperationException("Requisição sem dados.");
        var correlacao = IntegracaoVinculos.ObterImportacao(lote, tentativa, dados);
        var resposta = await ObterRespostaAsync(lote, tentativa, () => _importacao.ValidarEnvioAsync(correlacao, ct), ct);
        if (resposta.SessaoExpirada)
        {
            await FinalizarAsync(lote, "REJEITADO_SESSAO", "Sessão expirada; nenhum registro marcado como integrado.", ct);
            throw new InvalidOperationException(lote.Erro);
        }
        ValidarHttp(resposta);
        var retornos = QuestorImportacaoRetornoParser.Processar(resposta.Conteudo, dados, correlacao, lote.CodigoEmpresa);
        await _importacao.RegistrarRetornosAsync(retornos, ct);
        foreach (var retorno in retornos)
        {
            var item = lote.Itens.Single(x => x.HashChave == retorno.Origem.HashChave);
            item.IdQuestor = retorno.IdQuestor;
            item.Status = retorno.Completo ? "INTEGRADO" : retorno.IdQuestor != null ? "INTERVENCAO" : "RECUSADO";
            item.Erro = retorno.Erro;
        }
        if (retornos.Any(x => x.IdQuestor != null && !x.Completo))
            throw new InvalidOperationException("Há chave contábil retornada com erro na linha ou rateio; reenvio bloqueado até conferência.");
        var erros = retornos.Where(x => !x.Completo).Select(x => $"Linha {x.Origem.NumeroLinha}: {x.Erro}").ToArray();
        await FinalizarAsync(lote, erros.Length == 0 ? "CONCLUIDO" : "CONCLUIDO_COM_ERROS", erros.Length == 0 ? null : string.Join(Environment.NewLine, erros), ct);
        _logger.LogInformation("Lote {Lote}: {Total} processados, {Integrados} integrados, {Recusados} recusados.",
            lote.Id, retornos.Count, retornos.Count(x => x.Completo), erros.Length);
        if (erros.Length > 0) throw new InvalidOperationException(lote.Erro);
    }

    private async Task ProcessarExclusaoAsync(IntegracaoLote lote, CancellationToken ct)
    {
        var origem = IntegracaoVinculos.ObterExclusao(lote);
        var parametros = IntegracaoVinculos.MontarParametrosExclusao(origem);
        if (origem.CodigoEmpresa.ToString(System.Globalization.CultureInfo.InvariantCulture) != lote.CodigoEmpresa)
            throw new InvalidOperationException("Empresa difere da origem da exclusão.");
        while (true)
        {
            var tentativa = lote.Tentativas.SingleOrDefault(x => x.Etapa == "CONFIRMACAO")
                ?? lote.Tentativas.Single(x => x.Etapa == "SOLICITACAO");
            var body = JObject.Parse(tentativa.Requisicao);
            foreach (var campo in parametros.Properties())
                if (!JToken.DeepEquals(body[campo.Name], campo.Value))
                    throw new InvalidOperationException("Filtros da exclusão diferem da origem registrada.");
            if (tentativa.Etapa == "CONFIRMACAO")
            {
                var inicial = lote.Tentativas.Single(x => x.Etapa == "SOLICITACAO");
                var dialogoEsperado = QuestorExclusaoRetornoParser.ObterConfirmacao(JObject.Parse(inicial.Resposta!));
                if (dialogoEsperado == null || !JToken.DeepEquals(body["dialogs"], dialogoEsperado))
                    throw new InvalidOperationException("Confirmação não corresponde ao diálogo retornado.");
            }
            var resposta = await ObterRespostaAsync(lote, tentativa, () => _exclusao.ValidarExclusaoAsync(origem, ct), ct);
            if (resposta.SessaoExpirada)
            {
                await FinalizarAsync(lote, "REJEITADO_SESSAO", "Exclusão rejeitada por sessão expirada.", ct);
                throw new InvalidOperationException(lote.Erro);
            }
            ValidarHttp(resposta);
            var json = QuestorExclusaoRetornoParser.Ler(resposta.Conteudo);
            var dialogo = QuestorExclusaoRetornoParser.ObterConfirmacao(json);
            if (dialogo != null)
            {
                if (tentativa.Etapa != "SOLICITACAO") throw new InvalidOperationException("O Questor repetiu a confirmação; conferir manualmente.");
                parametros["dialogs"] = dialogo;
                var confirmacao = new IntegracaoTentativa { LoteId = lote.Id, Etapa = "CONFIRMACAO", Requisicao = parametros.ToString(Formatting.Indented) };
                await _controle.AdicionarTentativaAsync(confirmacao, ct);
                lote.Tentativas.Add(confirmacao);
                continue;
            }
            var quantidade = QuestorExclusaoRetornoParser.ObterQuantidadeExcluida(json);
            if (quantidade == 1)
            {
                await _exclusao.RegistrarExclusaoAsync(origem, ct);
                lote.Itens.Single().Status = "EXCLUIDO";
                await FinalizarAsync(lote, "CONCLUIDO", null, ct);
                _logger.LogInformation("Exclusão confirmada: lote {Lote}, chave Questor {Id}, HASH_CHAVE {Hash}.", lote.Id, origem.IdQuestor, origem.HashChave);
                return;
            }
            if (quantidade == 0)
            {
                lote.Itens.Single().Status = "RECUSADO";
                lote.Itens.Single().Erro = "O Questor informou zero exclusões; conferir a chave e a data importada.";
                await FinalizarAsync(lote, "NENHUM_EXCLUIDO", lote.Itens.Single().Erro, ct);
                throw new InvalidOperationException(lote.Erro);
            }
            throw new InvalidOperationException("Retorno não confirmou exatamente uma exclusão; novos envios bloqueados até conferência.");
        }
    }

    private async Task FinalizarAsync(IntegracaoLote lote, string status, string? erro, CancellationToken ct)
    {
        lote.Status = status; lote.Erro = erro; lote.Finalizado = true;
        if (status is "REJEITADO_SESSAO" or "CANCELADO_ANTES_ENVIO")
        {
            foreach (var item in lote.Itens.Where(x => x.Status == "PENDENTE"))
            {
                item.Status = status == "REJEITADO_SESSAO" ? "RECUSADO" : "INVALIDO";
                item.Erro = erro;
            }
        }
        await _controle.SalvarResultadoAsync(lote, ct);
    }

    private static void ValidarHttp(IntegracaoRespostaDto resposta)
    {
        if (resposta.HttpStatusCode is < 200 or >= 300)
            throw new InvalidOperationException($"HTTP {resposta.HttpStatusCode} não confirma o resultado; conferir retorno salvo no banco.");
    }
}
