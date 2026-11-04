using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using QuestorWorkerInteg.DTOs;
using QuestorWorkerInteg.Services;

namespace QuestorWorkerInteg.QuestorAPI;

public partial class ApiMethods
{
    private readonly SemaphoreSlim _importacaoLock = new(1, 1);
    private const string NomeEnvioPendente = "envio_pendente.json";

    public async Task<bool> RetomarEnvioLancamentosAsync(
        string diretorioSaida, string codigoEmpresa, CancellationToken cancellationToken = default)
    {
        await _importacaoLock.WaitAsync(cancellationToken);
        try
        {
            var arquivoPendente = Path.Combine(diretorioSaida, NomeEnvioPendente);

            if (!File.Exists(arquivoPendente)) 
                return false;

            var envio = JsonConvert.DeserializeObject<LancamentoContabilEnvioDto>(
                await File.ReadAllTextAsync(arquivoPendente, cancellationToken))
                ?? throw new InvalidOperationException($"Estado do envio inválido: {arquivoPendente}.");

            if (!File.Exists(envio.ArquivoResposta))
            {
                throw new InvalidOperationException(
                    $"Existe envio sem resposta confirmada ({arquivoPendente}). Conferir o Questor antes de liberar outro envio; o lote não será reenviado automaticamente.");
            }

            _logger.LogInformation("Retomando o registro do response salvo em {ArquivoResposta}.", envio.ArquivoResposta);

            var result = await ProcessarEnvioSalvoAsync(envio, arquivoPendente, codigoEmpresa, cancellationToken);

            if (!result.IsOk) 
                throw new InvalidOperationException(result.Error);

            return true;
        }
        finally 
        { 
            _importacaoLock.Release(); 
        }
    }

    public async Task<ResponseDto> ImportarLancamentosContabeisAsync(LancamentoContabilLayoutGenerationResult arquivos,
        string codigoEmpresa,
        CancellationToken cancellationToken = default)
    {
        await _importacaoLock.WaitAsync(cancellationToken);

        var marcadorCriado = false;

        var envioIniciado = false;

        LancamentoContabilEnvioDto? envio = null;

        var arquivoPendente = Path.Combine(Path.GetDirectoryName(arquivos.ImportBodyFilePath)!, NomeEnvioPendente);

        try
        {
            if (string.IsNullOrWhiteSpace(_endPoints.ImportacaoUrl))
                throw new InvalidOperationException("QuestorEndPoints:ImportacaoUrl não foi configurado.");

            if (string.IsNullOrWhiteSpace(codigoEmpresa))
                throw new InvalidOperationException("LancamentosContabeis:CodigoEmpresaQuestor não foi configurado.");

            if (File.Exists(arquivoPendente))
                throw new InvalidOperationException($"Há um envio pendente em {arquivoPendente}; processe o retorno antes de outro envio.");

            var jsonBody = await File.ReadAllTextAsync(arquivos.ImportBodyFilePath, cancellationToken);

            var body = JObject.Parse(jsonBody);

            var dados = body["dados"]?.Value<string>() ?? throw new InvalidOperationException("Body sem dados.");

            var correlacao = JsonConvert.DeserializeObject<LancamentoContabilCorrelacaoDto>(
                await File.ReadAllTextAsync(arquivos.CorrelationFilePath, cancellationToken))
                ?? throw new InvalidOperationException("Arquivo de correlação inválido.");

            correlacao.ValidarDados(dados);

            if (correlacao.Linhas.Count == 0) return new ResponseDto { IsOk = true };

            if (body["leiautes"] is not JArray leiautes || leiautes.Count == 0)
                throw new InvalidOperationException("Body sem os leiautes NLI.");

            envio = new LancamentoContabilEnvioDto
            {
                ArquivoBody = Path.GetFullPath(arquivos.ImportBodyFilePath),
                ArquivoCorrelacao = Path.GetFullPath(arquivos.CorrelationFilePath),
                ArquivoResposta = Path.GetFullPath(Path.ChangeExtension(arquivos.ImportBodyFilePath, null) + "_response.json"),
                CriadoEm = DateTime.Now
            };

            if (File.Exists(envio.ArquivoResposta) || File.Exists(Path.ChangeExtension(envio.ArquivoBody, null) + "_envio.json"))
                throw new InvalidOperationException("Este body já teve uma tentativa de envio. Use o response salvo ou gere um novo body para registros recusados.");
            
            // CreateNew também impede que dois processos enviem simultaneamente pela mesma outbox.
            await using (var marker = new FileStream(arquivoPendente, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                marcadorCriado = true;
                await JsonSerializerToStreamAsync(marker, envio, cancellationToken);
            }

            using (var scope = _serviceProvider.CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<ILancamentoContabilRepository>()
                    .ValidarEnvioAsync(correlacao, cancellationToken);
            }

            envio.Estado = "ENVIANDO";

            await SalvarEstadoEnvioAsync(arquivoPendente, envio, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            envioIniciado = true;

            _logger.LogInformation("Enviando {Linhas} registros contábeis ao Questor.", correlacao.Linhas.Count);
            

            //#############################
            using var response = await EnviarImportacaoComAutenticacaoAsync(jsonBody, cancellationToken);
            //#############################


            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            // O retorno é preservado antes de qualquer alteração nos registros de origem.
            await File.WriteAllTextAsync(envio.ArquivoResposta, FormatarRespostaParaArquivo(responseBody), new UTF8Encoding(false), CancellationToken.None);

            envio.HttpStatusCode = (int)response.StatusCode;

            envio.SessaoExpirada = await IsAuthenticationExpiredAsync(response, CancellationToken.None, exigirEvidencia: true);

            envio.Estado = "RESPOSTA_RECEBIDA";

            await SalvarEstadoEnvioAsync(arquivoPendente, envio, CancellationToken.None);

            return await ProcessarEnvioSalvoAsync(arquivos,envio, arquivoPendente, codigoEmpresa, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (marcadorCriado && !envioIniciado && envio != null)
                ArquivarEnvio(envio, arquivoPendente, "CANCELADO_ANTES_ENVIO");

            throw;
        }
        catch (Exception ex)
        {
            if (marcadorCriado && !envioIniciado && envio != null)
                ArquivarEnvio(envio, arquivoPendente, "CANCELADO_ANTES_ENVIO");

            _logger.LogError("Importação interrompida: {Erro}. Estado do envio: {ArquivoEstado}.", ex.GetBaseException().Message, arquivoPendente);

            return new ResponseDto { IsOk = false, Error = ex.GetBaseException().Message };
        }
        finally { _importacaoLock.Release(); }
    }

    private async Task<HttpResponseMessage> EnviarImportacaoComAutenticacaoAsync(string jsonBody, CancellationToken cancellationToken)
    {
        var version = Volatile.Read(ref _authenticationVersion);

        var response = await EnviarBodyImportacaoAsync(jsonBody, cancellationToken);

        try
        {
            if (!await IsAuthenticationExpiredAsync(response, cancellationToken, exigirEvidencia: true)) 
                return response;

            var login = await ReauthenticateIfNeededAsync(version, cancellationToken);
            if (!login.IsOk)
            {
                _logger.LogError("Não foi possível renovar a sessão para importar: {Erro}.", login.Error);
                return response;
            }

        }
        catch 
        { 
            response.Dispose(); 
            throw; 
        }

        response.Dispose();

        _logger.LogInformation("Sessão renovada; repetindo uma vez a importação rejeitada por expiração.");

        return await EnviarBodyImportacaoAsync(jsonBody, cancellationToken);
    }

    private async Task<HttpResponseMessage> EnviarBodyImportacaoAsync(string jsonBody, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _endPoints.ImportacaoUrl)
        {
            Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
        };

        AplicarSessaoQuestor(request);

        return await _httpClient.SendAsync(request, cancellationToken);
    }

    private async Task<ResponseDto> ProcessarEnvioSalvoAsync(LancamentoContabilLayoutGenerationResult arquivos,
        LancamentoContabilEnvioDto envio, string arquivoPendente, string codigoEmpresa, CancellationToken cancellationToken)
    {
        var raw = await File.ReadAllTextAsync(envio.ArquivoResposta, cancellationToken);

        if (envio.SessaoExpirada)
        {
            ArquivarEnvio(envio, arquivoPendente, "REJEITADO_SESSAO");
            return new ResponseDto { IsOk = false, Error = "Importação rejeitada por sessão expirada; nenhum registro marcado como integrado.", Data = raw };
        }

        var body = JObject.Parse(await File.ReadAllTextAsync(envio.ArquivoBody, cancellationToken));

        var dados = body["dados"]?.Value<string>() ?? throw new InvalidOperationException("Body salvo sem dados.");

        var correlacao = JsonConvert.DeserializeObject<LancamentoContabilCorrelacaoDto>(
            await File.ReadAllTextAsync(envio.ArquivoCorrelacao, cancellationToken))
            ?? throw new InvalidOperationException("Correlação salva inválida.");

        var retornos = QuestorImportacaoRetornoParser.Processar(raw, dados, correlacao, codigoEmpresa);

        using var scope = _serviceProvider.CreateScope();

        var atualizados = await scope.ServiceProvider
            .GetRequiredService<ILancamentoContabilRepository>()
            .RegistrarRetornosAsync(retornos, cancellationToken);

        foreach (var erro in retornos.Where(x => !x.Completo))
        {
            _logger.LogError("Importação, linha {Linha}, HASH_CHAVE {Hash}: {Erro}", erro.Origem.NumeroLinha, erro.Origem.HashChave, erro.Erro);
        }

        if (retornos.Any(x => x.IdQuestor != null && !x.Completo))
        {
            throw new InvalidOperationException(
                $"Há chave contábil retornada com falha na própria linha ou nos rateios; conferir o Questor usando {envio.ArquivoResposta}. Reenvio automático bloqueado.");
        }

        var erros = retornos.Where(x => !x.Completo).Select(x => $"Linha {x.Origem.NumeroLinha}: {x.Erro}").ToArray();

        ArquivarEnvio(envio, arquivoPendente, erros.Length == 0 ? "CONCLUIDO" : "CONCLUIDO_COM_ERROS");

        _logger.LogInformation("{total} Processados, {Integrados} Integrados, {Erros} Recusados, {Atualizados} Registros Atualizados.",
            (arquivos.LancamentosGerados+ arquivos.LancamentosIgnorados), retornos.Count(x => x.Completo), erros.Length, atualizados);

        return new ResponseDto 
        { 
            IsOk = erros.Length == 0, 
            Error = erros.Length == 0 ? null : string.Join(Environment.NewLine, erros), 
            Data = raw 
        };
    }

    private static string FormatarRespostaParaArquivo(string conteudo)
    {
        try
        {
            using var reader = new JsonTextReader(new StringReader(conteudo))
            {
                DateParseHandling = DateParseHandling.None
            };
            var json = JToken.Load(reader);

            // Não descarta conteúdo adicional caso a resposta não seja um único JSON.
            if (reader.Read()) return conteudo;

            return json.ToString(Formatting.Indented);
        }
        catch (JsonException)
        {
            // Respostas inesperadas, como HTML, também precisam ser preservadas.
            return conteudo;
        }
    }

    private static async Task SalvarEstadoEnvioAsync(string path, LancamentoContabilEnvioDto envio, CancellationToken cancellationToken)
    {
        var temporary = path + ".tmp";
        await File.WriteAllTextAsync(temporary, JsonConvert.SerializeObject(envio, Formatting.Indented), new UTF8Encoding(false), cancellationToken);
        File.Move(temporary, path, true);
    }

    private static async Task JsonSerializerToStreamAsync(Stream stream, LancamentoContabilEnvioDto envio, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(envio, Formatting.Indented));
        await stream.WriteAsync(bytes, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static void ArquivarEnvio(LancamentoContabilEnvioDto envio, string arquivoPendente, string estado)
    {
        envio.Estado = estado;
        // Preserva os artefatos para auditoria; o marcador ativo só é removido por uma operação concluída.
        File.WriteAllText(arquivoPendente, JsonConvert.SerializeObject(envio, Formatting.Indented), new UTF8Encoding(false));
        File.Move(arquivoPendente, Path.ChangeExtension(envio.ArquivoBody, null) + "_envio.json");
    }
}
