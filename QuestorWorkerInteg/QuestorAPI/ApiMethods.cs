using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using QuestorWorkerInteg.DTOs;
using QuestorWorkerInteg.Models;
using QuestorWorkerInteg.Services;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace QuestorWorkerInteg.QuestorAPI
{
    public partial class ApiMethods
    {
        private readonly HttpClient _httpClient;
        private readonly LoginQuestorSettings _loginSettings;
        private readonly QuestorEndPoints _endPoints;
        private readonly CookieContainer _cookieContainer;
        private readonly ILogger<ApiMethods> _logger;
        private readonly IServiceProvider _serviceProvider;
        private readonly SemaphoreSlim _authenticationLock = new(1, 1);
        private int _authenticationVersion;

        public ApiMethods(
            IHttpClientFactory httpClientFactory,
            IOptions<LoginQuestorSettings> loginOptions,
            IOptions<QuestorEndPoints> endPointOptions, CookieContainer cookieContainer, ILogger<ApiMethods> logger, IServiceProvider serviceProvider)
        {
            _httpClient = httpClientFactory.CreateClient("QuestorClient");
            _loginSettings = loginOptions.Value;
            _endPoints = endPointOptions.Value;
            _cookieContainer = cookieContainer;
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        public async Task<ResponseDto> LoginAsync(CancellationToken cancellationToken = default)
        {
            await _authenticationLock.WaitAsync(cancellationToken);
            try
            {
                var result = await AuthenticateAsync(cancellationToken);
                if (result.IsOk)
                {
                    Interlocked.Increment(ref _authenticationVersion);
                }

                return result;
            }
            finally
            {
                _authenticationLock.Release();
            }
        }

        private async Task<ResponseDto> AuthenticateAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                LimparCookieSessaoQuestor();
                var formData = new Dictionary<string, string>
                {
                    { "LogonName", _loginSettings.LogonName! },
                    { "PlainPassword", _loginSettings.PlainPassword! }
                };

                using var content = new FormUrlEncodedContent(formData);
                using var response = await _httpClient.PostAsync(_endPoints.LogonUrl, content, cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    return new ResponseDto
                    {
                        IsOk = false,
                        Error = $"Erro ao autenticar: {response.StatusCode}"
                    };
                }

                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                if (ObterCookieSessaoQuestor() == null)
                {
                    return new ResponseDto
                    {
                        IsOk = false,
                        Error = "O login não retornou um cookie QuestorCloud válido. Verifique as credenciais e o endereço de login."
                    };
                }
                return new ResponseDto { IsOk = true, Data = body };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return new ResponseDto
                {
                    IsOk = false,
                    Error = ex.GetBaseException().Message
                };
            }
        }
        public async Task<ResponseDto> GetQuestorContaContabilAsync(int displayStart)
        {
            try
            {
                var qtdItens = 0;
                int lenth = Convert.ToInt16(_endPoints.DisplayLength);
                do
                {
                    var endpoint = _endPoints.ContaContabilUrl?.Replace("[DisplayStart]", displayStart.ToString()).Replace("[DisplayLength]", _endPoints.DisplayLength);

                    var authenticationVersion = Volatile.Read(ref _authenticationVersion);
                    using var response = await SendWithAuthenticationRetryAsync(endpoint, authenticationVersion);

                    if (!response.IsSuccessStatusCode)
                    {
                        return new ResponseDto
                        {
                            IsOk = false,
                            Error = $"Erro ao buscar contas contábeis Questor: {response.StatusCode}"
                        };
                    }

                    var bodyResponse = await response.Content.ReadAsStringAsync();
                    var jsonResponse = JsonConvert.DeserializeObject<ContaContabilResponseDto>(bodyResponse);

                    if (jsonResponse == null)
                    {
                        return new ResponseDto
                        {
                            IsOk = false,
                            Error = "Contas contábeis Questor não encontradas."
                        };
                    }

                    var itens = MapToItems(jsonResponse);

                    qtdItens = itens.Count;

                    using var scope = _serviceProvider.CreateScope();
                    var _repository = scope.ServiceProvider.GetRequiredService<ContaContabilRepository>();

                    var houveAlteracao = false;

                    foreach (var item in itens)
                    {
                        var codigoEmpresa = item.CodigoEmpresa;
                        var contactb = item.Contactb;

                        if (string.IsNullOrWhiteSpace(codigoEmpresa) || string.IsNullOrWhiteSpace(contactb))
                        {
                            continue;
                        }

                        var existingItem = await _repository.FindAsync(codigoEmpresa, contactb);
                        if (existingItem == null)
                        {
                            item.DataCriacao = DateTime.Now;
                            item.DataAtualizacao = null;
                            _repository.Add(item);
                            houveAlteracao = true;
                            continue;
                        }

                        if (_repository.UpdateIfChanged(existingItem, item))
                        {
                            houveAlteracao = true;
                        }
                    }

                    if (houveAlteracao)
                    {
                        await _repository.SaveChangesAsync();
                    }

                    displayStart += itens.Count;

} while (qtdItens >= lenth);

                return new ResponseDto
                {
                    IsOk = true,
                };
            }
            catch (Exception ex)
            {
                return new ResponseDto
                {
                    IsOk = false,
                    Error = ex.GetBaseException().Message
                };
            }
        }

private async Task<HttpResponseMessage> SendWithAuthenticationRetryAsync(string? endpoint, int authenticationVersion)
        {
            var response = await SendContaContabilRequestAsync(endpoint);
            if (!await IsAuthenticationExpiredAsync(response))
            {
                return response;
            }

            response.Dispose();
            var login = await ReauthenticateIfNeededAsync(authenticationVersion);
            if (!login.IsOk)
            {
                throw new HttpRequestException($"A sessão do Questor expirou e a nova autenticação falhou: {login.Error}");
            }

            _logger.LogInformation("Sessão do Questor renovada após expiração.");
            var retryResponse = await SendContaContabilRequestAsync(endpoint);
            if (await IsAuthenticationExpiredAsync(retryResponse))
            {
                retryResponse.Dispose();
                throw new HttpRequestException("A sessão do Questor permaneceu expirada após renovar a autenticação.");
            }

            return retryResponse;
        }

        private async Task<ResponseDto> ReauthenticateIfNeededAsync(int failedRequestVersion, CancellationToken cancellationToken = default)
        {
            await _authenticationLock.WaitAsync(cancellationToken);
            try
            {
                if (failedRequestVersion != Volatile.Read(ref _authenticationVersion))
                {
                    return new ResponseDto { IsOk = true };
                }

                var result = await AuthenticateAsync(cancellationToken);
                if (result.IsOk)
                {
                    Interlocked.Increment(ref _authenticationVersion);
                }

                return result;
            }
            finally
            {
                _authenticationLock.Release();
            }
        }

        private async Task<HttpResponseMessage> SendContaContabilRequestAsync(string? endpoint)
        {
            var body = new { Filter = new { CODIGOEMPRESA = "1075" } };
            var json = JsonConvert.SerializeObject(body);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint) { Content = content };

            AplicarSessaoQuestor(request);

            return await _httpClient.SendAsync(request);
        }

        private static async Task<bool> IsAuthenticationExpiredAsync(
            HttpResponseMessage response, CancellationToken cancellationToken = default, bool exigirEvidencia = false)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                || (!exigirEvidencia && response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.RedirectMethod
                    or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect))
            {
                return true;
            }

            var finalPath = response.RequestMessage?.RequestUri?.AbsolutePath;
            if (!string.IsNullOrWhiteSpace(finalPath)
                && finalPath.Contains("login", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (response.Headers.Location?.ToString().Contains("login", StringComparison.OrdinalIgnoreCase) == true)
            {
                return true;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(body))
            {
                try
                {
                    var json = JsonConvert.DeserializeObject<Newtonsoft.Json.Linq.JObject>(body);
                    var errorCode = json?["errorCode"]?.ToString();
                    var errorMessage = json?["errorText"]?.ToString()
                        ?? json?["error"]?["Exception"]?["Exception"]?.ToString();
                    if (errorCode == "401")
                    {
                        return true;
                    }

                    if (errorMessage?.Contains("Não autorizado ou sessão expirada", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        return true;
                    }

                    // O Questor também retorna JSON válido com Content-Type text/html.
                    if (json != null) return false;
                }
                catch (JsonException)
                {
                    // Nem todas as respostas de erro do Questor são JSON.
                }
            }

            return !exigirEvidencia && string.Equals(
                response.Content.Headers.ContentType?.MediaType,
                "text/html",
                StringComparison.OrdinalIgnoreCase);
        }
        private List<AppQContaContabil> MapToItems(ContaContabilResponseDto response)
        {
            var result = new List<AppQContaContabil>();

            foreach (var row in response.aaData)
            {
                var item = new AppQContaContabil
                {
                    CodigoEmpresa = row.ElementAtOrDefault(0),
                    Contactb = row.ElementAtOrDefault(1),
                    TipoConta = row.ElementAtOrDefault(2),
                    ClassifConta = row.ElementAtOrDefault(3),
                    DescrConta = row.ElementAtOrDefault(4),
                    ApelidoConta = row.ElementAtOrDefault(5),
                    ContaImob = row.ElementAtOrDefault(6),
                    TipoControleContabil = row.ElementAtOrDefault(7),
                    DescrContaAux = row.ElementAtOrDefault(8),
                    TipoContaAux = row.ElementAtOrDefault(9),
                    InscrFederal = row.ElementAtOrDefault(10),
                    DescrContaCliFor = row.ElementAtOrDefault(11),
                };

                result.Add(item);
            }

            return result;
        }
    }
}
