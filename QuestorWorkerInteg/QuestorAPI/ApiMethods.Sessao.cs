using System.Net;

namespace QuestorWorkerInteg.QuestorAPI;

public partial class ApiMethods
{
    private Uri QuestorBaseUri => _httpClient.BaseAddress
        ?? new Uri(_endPoints.BaseUrl ?? throw new InvalidOperationException("BaseUrl do Questor não configurada."));

    private Cookie? ObterCookieSessaoQuestor()
        => _cookieContainer.GetCookies(new Uri(QuestorBaseUri, "/home/"))
            .Cast<Cookie>().LastOrDefault(x => x.Name == "QuestorCloud" && !x.Expired);

    private void LimparCookieSessaoQuestor()
    {
        var host = QuestorBaseUri.Host;
        foreach (var cookie in _cookieContainer.GetAllCookies().Cast<Cookie>()
            .Where(x => x.Name == "QuestorCloud" && string.Equals(x.Domain.TrimStart('.'), host, StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            // LoginModulo rejeita uma nova autenticação quando recebe a sessão anterior.
            // Mantém também o atributo interno de domínio implícito do cookie recebido.
            cookie.Expired = true;
            _cookieContainer.Add(cookie);
        }
    }

    private void AplicarSessaoQuestor(HttpRequestMessage request)
    {
        var destino = request.RequestUri is { IsAbsoluteUri: true } absolute
            ? absolute : new Uri(QuestorBaseUri, request.RequestUri!);

        if (!string.Equals(destino.Scheme, QuestorBaseUri.Scheme, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(destino.Host, QuestorBaseUri.Host, StringComparison.OrdinalIgnoreCase)
            || destino.Port != QuestorBaseUri.Port)
        {
            throw new InvalidOperationException("A sessão só pode ser usada no mesmo servidor configurado para o Questor.");
        }

        var sessao = ObterCookieSessaoQuestor();

        if (sessao == null) return;

        if (_cookieContainer.GetCookies(destino).Cast<Cookie>().Any(x => x.Name == sessao.Name && !x.Expired)) 
            return;

        // O servidor limita o cookie a /home, mas /api também exige a mesma sessão.
        request.Headers.Add("Cookie", $"{sessao.Name}={sessao.Value}");

    }
}
