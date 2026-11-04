using System.Globalization;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using QuestorWorkerInteg.DTOs;
using QuestorWorkerInteg.Services;

namespace QuestorWorkerInteg.QuestorAPI;

public partial class ApiMethods
{
    private const string NomeExclusaoPendente = "exclusao_pendente.json";

    public async Task<bool> RetomarExclusaoLancamentoAsync(string diretorio, int empresa, CancellationToken cancellationToken)
    {
        await _importacaoLock.WaitAsync(cancellationToken);
        try
        {
            using var bloqueio = AdquirirBloqueioExclusao(diretorio);
            var marcador = Path.Combine(diretorio, NomeExclusaoPendente);
            if (!File.Exists(marcador)) return false;
            var envio = JsonConvert.DeserializeObject<ExclusaoLancamentoEnvioDto>(
                await File.ReadAllTextAsync(marcador, cancellationToken))
                ?? throw new InvalidOperationException("Marcador de exclusão inválido.");
            if (envio.Origem.CodigoEmpresa != empresa)
                throw new InvalidOperationException("A empresa configurada difere da exclusão pendente.");

            _logger.LogInformation("Retomando exclusão pendente do HASH_CHAVE {Hash}.", envio.Origem.HashChave);
            await ProcessarExclusaoAsync(envio, marcador, cancellationToken);
            return true;
        }
        finally { _importacaoLock.Release(); }
    }

    public async Task ExcluirLancamentoContabilAsync(
        ExclusaoLancamentoContabilDto origem, string diretorio, CancellationToken cancellationToken)
    {
        await _importacaoLock.WaitAsync(cancellationToken);
        try
        {
            MontarParametrosExclusao(origem);
            using var bloqueio = AdquirirBloqueioExclusao(diretorio);
            var marcador = Path.Combine(diretorio, NomeExclusaoPendente);
            var identificador = $"exclusao_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}";
            var envio = new ExclusaoLancamentoEnvioDto
            {
                Origem = origem,
                Identificador = identificador,
                ArquivoResposta = Path.Combine(diretorio, identificador + "_solicitacao_response.json")
            };
            await using (var stream = new FileStream(marcador, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(envio, Formatting.Indented));
                await stream.WriteAsync(bytes, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            await ProcessarExclusaoAsync(envio, marcador, cancellationToken);
        }
        finally { _importacaoLock.Release(); }
    }

    private async Task ProcessarExclusaoAsync(ExclusaoLancamentoEnvioDto envio, string marcador, CancellationToken cancellationToken)
    {
        var parametros = MontarParametrosExclusao(envio.Origem);
        var diretorio = Path.GetDirectoryName(marcador)!;
        if (envio.Etapa is not ("SOLICITACAO" or "CONFIRMACAO"))
            throw new InvalidOperationException("Etapa de exclusão inválida; conferir o marcador.");

        if (envio.Etapa == "CONFIRMACAO")
        {
            var primeira = await LerRespostaExclusaoAsync(
                Path.Combine(diretorio, envio.Identificador + "_solicitacao_response.json"), cancellationToken);
            ValidarHttpExclusao(primeira);
            parametros["dialogs"] = QuestorExclusaoRetornoParser.ObterConfirmacao(
                QuestorExclusaoRetornoParser.Ler(primeira.Conteudo.ToString()))
                ?? throw new InvalidOperationException("Confirmação sem o diálogo da primeira chamada.");
        }

        while (true)
        {
            ExclusaoLancamentoRespostaDto resposta;
            if (File.Exists(envio.ArquivoResposta))
            {
                resposta = await LerRespostaExclusaoAsync(envio.ArquivoResposta, cancellationToken);
            }
            else
            {
                if (envio.EnvioIniciado)
                    throw new InvalidOperationException($"Exclusão sem retorno confirmado: {marcador}. Conferir o Questor; não haverá reenvio automático.");

                if (string.IsNullOrWhiteSpace(_endPoints.ExclusaoUrl))
                    throw new InvalidOperationException("QuestorEndPoints:ExclusaoUrl não foi configurado.");

                using var scope = _serviceProvider.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IExclusaoLancamentoContabilRepository>();
                try
                {
                    await repository.ValidarExclusaoAsync(envio.Origem, cancellationToken);
                }
                catch (InvalidOperationException) when (envio.Etapa == "SOLICITACAO")
                {
                    ArquivarExclusao(envio, marcador, "CANCELADO_ANTES_ENVIO");
                    throw;
                }

                var arquivoBody = Path.Combine(diretorio, envio.Identificador + "_" + envio.Etapa.ToLowerInvariant() + "_body.json");
                var jsonBody = parametros.ToString(Formatting.Indented);
                await File.WriteAllTextAsync(arquivoBody, jsonBody, new UTF8Encoding(false), cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                envio.EnvioIniciado = true;
                await SalvarEstadoExclusaoAsync(marcador, envio, CancellationToken.None);

                _logger.LogInformation("Exclusão {Etapa}: chave Questor {Id}, HASH_CHAVE {Hash}.",
                    envio.Etapa, envio.Origem.IdQuestor, envio.Origem.HashChave);
                using var http = await EnviarExclusaoComAutenticacaoAsync(jsonBody, cancellationToken);
                // Após receber a resposta, preservá-la mesmo se o encerramento do serviço for solicitado.
                var conteudo = await http.Content.ReadAsStringAsync(CancellationToken.None);
                JToken conteudoSalvo;
                try { conteudoSalvo = JToken.Parse(conteudo); }
                catch (JsonException) { conteudoSalvo = new JValue(conteudo); }
                resposta = new ExclusaoLancamentoRespostaDto
                {
                    HttpStatusCode = (int)http.StatusCode,
                    SessaoExpirada = await IsAuthenticationExpiredAsync(http, CancellationToken.None, exigirEvidencia: true),
                    Conteudo = conteudoSalvo
                };
                // Envelope único mantém o HTTP e o conteúdo juntos para uma retomada confiável.
                await SalvarEstadoExclusaoAsync(envio.ArquivoResposta, resposta, CancellationToken.None);
            }

            if (resposta.SessaoExpirada)
            {
                ArquivarExclusao(envio, marcador, "REJEITADO_SESSAO");
                throw new InvalidOperationException("Exclusão rejeitada por sessão expirada; nenhum registro marcado como excluído.");
            }
            ValidarHttpExclusao(resposta);
            var json = QuestorExclusaoRetornoParser.Ler(resposta.Conteudo.ToString());
            var dialogo = QuestorExclusaoRetornoParser.ObterConfirmacao(json);
            if (dialogo != null)
            {
                if (envio.Etapa != "SOLICITACAO")
                    throw new InvalidOperationException("O Questor repetiu a confirmação; conferir a exclusão antes de prosseguir.");
                parametros["dialogs"] = dialogo;
                envio.Etapa = "CONFIRMACAO";
                envio.EnvioIniciado = false;
                envio.ArquivoResposta = Path.Combine(diretorio, envio.Identificador + "_confirmacao_response.json");
                await SalvarEstadoExclusaoAsync(marcador, envio, CancellationToken.None);
                continue;
            }

            var quantidade = QuestorExclusaoRetornoParser.ObterQuantidadeExcluida(json);
            if (quantidade == 1)
            {
                using var scope = _serviceProvider.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IExclusaoLancamentoContabilRepository>()
                    .RegistrarExclusaoAsync(envio.Origem, cancellationToken);
                ArquivarExclusao(envio, marcador, "CONCLUIDO");
                _logger.LogInformation("Exclusão confirmada: chave Questor {Id}, HASH_CHAVE {Hash}.", envio.Origem.IdQuestor, envio.Origem.HashChave);
                return;
            }
            if (quantidade == 0)
            {
                ArquivarExclusao(envio, marcador, "NENHUM_EXCLUIDO");
                throw new InvalidOperationException("O Questor informou zero exclusões. Conferir a chave e a data efetivamente importada; origem não atualizada.");
            }

            // Uma mensagem genérica de erro não comprova que a exclusão não aconteceu.
            throw new InvalidOperationException($"Retorno de exclusão não confirmou exatamente um lançamento. Conferir {envio.ArquivoResposta}; novos envios de exclusão bloqueados.");
        }
    }

    private static JObject MontarParametrosExclusao(ExclusaoLancamentoContabilDto origem)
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

    private async Task<HttpResponseMessage> EnviarExclusaoComAutenticacaoAsync(string body, CancellationToken cancellationToken)
    {
        var version = Volatile.Read(ref _authenticationVersion);
        var response = await EnviarBodyExclusaoAsync(body, cancellationToken);
        try
        {
            if (!await IsAuthenticationExpiredAsync(response, cancellationToken, exigirEvidencia: true)) return response;
            var login = await ReauthenticateIfNeededAsync(version, cancellationToken);
            if (!login.IsOk) return response;
        }
        catch { response.Dispose(); throw; }
        response.Dispose();
        _logger.LogInformation("Sessão renovada; repetindo uma vez a exclusão rejeitada por expiração.");
        return await EnviarBodyExclusaoAsync(body, cancellationToken);
    }

    private async Task<HttpResponseMessage> EnviarBodyExclusaoAsync(string body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _endPoints.ExclusaoUrl)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        AplicarSessaoQuestor(request);
        return await _httpClient.SendAsync(request, cancellationToken);
    }

    private static void ValidarHttpExclusao(ExclusaoLancamentoRespostaDto resposta)
    {
        if (resposta.HttpStatusCode < 200 || resposta.HttpStatusCode >= 300 || resposta.SessaoExpirada)
            throw new InvalidOperationException($"Resposta HTTP {resposta.HttpStatusCode} não confirma a exclusão; conferir o retorno salvo.");
    }

    private static FileStream AdquirirBloqueioExclusao(string diretorio)
    {
        Directory.CreateDirectory(diretorio);
        // A trava também cobre a retomada, que pode precisar enviar a confirmação.
        // O arquivo permanece, mas a exclusividade só dura enquanto o handle está aberto.
        return new FileStream(Path.Combine(diretorio, "exclusao.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private static async Task<ExclusaoLancamentoRespostaDto> LerRespostaExclusaoAsync(string path, CancellationToken cancellationToken)
        => JsonConvert.DeserializeObject<ExclusaoLancamentoRespostaDto>(await File.ReadAllTextAsync(path, cancellationToken))
            ?? throw new InvalidOperationException("Arquivo de retorno da exclusão inválido.");

    private static async Task SalvarEstadoExclusaoAsync(string path, object estado, CancellationToken cancellationToken)
    {
        var temporario = path + ".tmp";
        await File.WriteAllTextAsync(temporario, JsonConvert.SerializeObject(estado, Formatting.Indented), new UTF8Encoding(false), cancellationToken);
        File.Move(temporario, path, true);
    }

    private static void ArquivarExclusao(ExclusaoLancamentoEnvioDto envio, string marcador, string estado)
    {
        var arquivo = Path.Combine(Path.GetDirectoryName(marcador)!, envio.Identificador + "_estado.json");
        // A gravação e o arquivamento mantêm os filtros e a origem associados às respostas.
        var conteudo = JObject.FromObject(envio);
        conteudo["Estado"] = estado;
        var temporario = marcador + ".tmp";
        File.WriteAllText(temporario, conteudo.ToString(Formatting.Indented), new UTF8Encoding(false));
        File.Move(temporario, marcador, true);
        File.Move(marcador, arquivo);
    }
}
