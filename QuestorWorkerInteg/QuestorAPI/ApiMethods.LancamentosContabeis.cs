using System.Text;
using QuestorWorkerInteg.DTOs;

namespace QuestorWorkerInteg.QuestorAPI;

public partial class ApiMethods
{
    private readonly SemaphoreSlim _importacaoLock = new(1, 1);

    public async Task<IntegracaoRespostaDto> EnviarOperacaoControladaAsync(
        string tipo, string requisicao, CancellationToken cancellationToken)
    {
        var endpoint = tipo switch
        {
            "IMPORTACAO" => _endPoints.ImportacaoUrl,
            "EXCLUSAO" => _endPoints.ExclusaoUrl,
            _ => throw new ArgumentException("Operação inválida.", nameof(tipo))
        };
        if (string.IsNullOrWhiteSpace(endpoint)) throw new InvalidOperationException("Endpoint da operação não configurado.");

        await _importacaoLock.WaitAsync(cancellationToken);
        try
        {
            using var response = await EnviarComAutenticacaoAsync(endpoint, requisicao, cancellationToken);
            var conteudo = await response.Content.ReadAsStringAsync(CancellationToken.None);
            return new IntegracaoRespostaDto((int)response.StatusCode,
                await IsAuthenticationExpiredAsync(response, CancellationToken.None, exigirEvidencia: true), conteudo);
        }
        finally { _importacaoLock.Release(); }
    }

    private async Task<HttpResponseMessage> EnviarComAutenticacaoAsync(string endpoint, string body, CancellationToken ct)
    {
        var version = Volatile.Read(ref _authenticationVersion);
        var response = await EnviarBodyAsync(endpoint, body, ct);
        try
        {
            if (!await IsAuthenticationExpiredAsync(response, ct, exigirEvidencia: true)) return response;
            var login = await ReauthenticateIfNeededAsync(version, ct);
            if (!login.IsOk) return response;

            response.Dispose();
            _logger.LogInformation("Sessão renovada; repetindo uma vez a operação rejeitada por expiração.");
            return await EnviarBodyAsync(endpoint, body, ct);
        }
        catch { response.Dispose(); throw; }
    }

    private async Task<HttpResponseMessage> EnviarBodyAsync(string endpoint, string body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        AplicarSessaoQuestor(request);
        return await _httpClient.SendAsync(request, ct);
    }
}
