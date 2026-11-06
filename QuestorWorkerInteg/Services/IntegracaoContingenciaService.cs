using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using QuestorWorkerInteg.DTOs;
using QuestorWorkerInteg.Models;
using System.Data.Common;
using System.Text;

namespace QuestorWorkerInteg.Services;

public sealed class IntegracaoContingenciaService
{
    private readonly string _diretorio;
    private readonly IntegracaoControleRepository _repository;
    private readonly ILogger<IntegracaoContingenciaService> _logger;

    public IntegracaoContingenciaService(IConfiguration config, IntegracaoControleRepository repository,
        ILogger<IntegracaoContingenciaService> logger)
    {
        var path = config["ControleIntegracao:DiretorioContingencia"] ?? "outbox/contingencia";
        _diretorio = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path));
        _repository = repository; _logger = logger;
    }

    public static bool EhFalhaBanco(Exception ex)
        => ex is DbException or DbUpdateException || ex.InnerException != null && EhFalhaBanco(ex.InnerException);

    public async Task PreservarAsync(IntegracaoLote lote, IntegracaoTentativa tentativa)
    {
        if (lote.Id <= 0 || tentativa.Id <= 0 || tentativa.LoteId != lote.Id)
            throw new InvalidOperationException("Retorno sem vínculo válido entre lote e tentativa.");
        var contingencia = new IntegracaoContingenciaDto(lote.Id, tentativa.Id,
            new IntegracaoRespostaDto(tentativa.HttpStatusCode!.Value, tentativa.SessaoExpirada, tentativa.Resposta!), DateTime.Now);
        try
        {
            var path = await SalvarArquivoAsync($"contingencia_{tentativa.Id}", contingencia);
            _logger.LogError("Falha no banco; retorno do lote {Lote} preservado em {Arquivo}. Não reenviar a operação.", lote.Id, path);
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Não foi possível preservar o retorno nem no banco nem em arquivo. Lote {Lote}, tentativa {Tentativa}; conferir o Questor antes de qualquer liberação.", lote.Id, tentativa.Id);
            throw;
        }
    }

    public async Task RegistrarErroAsync(string operacao, Exception erro, long? loteId = null)
    {
        try
        {
            var path = await SalvarArquivoAsync($"erro_{operacao.ToLowerInvariant()}", new
            {
                Operacao = operacao, LoteId = loteId, Data = DateTime.Now,
                Erro = erro.GetBaseException().Message
            });
            _logger.LogInformation("Diagnóstico da operação salvo em {Arquivo}.", path);
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Não foi possível salvar o arquivo de erro da operação {Operacao}.", operacao);
        }
    }

    private async Task<string> SalvarArquivoAsync(string prefixo, object conteudo)
    {
        Directory.CreateDirectory(_diretorio);
        var path = Path.Combine(_diretorio, $"{prefixo}_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.json");
        var temp = path + ".tmp";
        await File.WriteAllTextAsync(temp, JsonConvert.SerializeObject(conteudo, Formatting.Indented), new UTF8Encoding(false), CancellationToken.None);
        File.Move(temp, path);
        return path;
    }

    public async Task RecuperarAsync(string empresa, CancellationToken ct)
    {
        if (!Directory.Exists(_diretorio)) return;
        if (Directory.EnumerateFiles(_diretorio, "contingencia_*.tmp").Any())
            throw new InvalidOperationException("Há arquivo de contingência incompleto; conferir antes de novos envios.");
        foreach (var path in Directory.EnumerateFiles(_diretorio, "contingencia_*.json").OrderBy(x => x))
        {
            var registro = JObject.Parse(await File.ReadAllTextAsync(path, ct));
            var loteId = registro["LoteId"]?.Value<string>() ?? throw new InvalidOperationException("Contingência sem lote.");
            var tentativaId = registro["TentativaId"]?.Value<string>() ?? throw new InvalidOperationException("Contingência sem tentativa.");
            if (!long.TryParse(loteId, out var id) || id <= 0 || !long.TryParse(tentativaId, out var tid) || tid <= 0)
                throw new InvalidOperationException("Contingência com IDs de controle anteriores; conferir o arquivo manualmente.");
            var lote = await _repository.ObterAsync(id, ct);
            if (lote.CodigoEmpresa != empresa) continue;
            var tentativa = lote.Tentativas.Single(x => x.Id == tid && x.LoteId == lote.Id);
            var resposta = registro["Resposta"]?.ToObject<IntegracaoRespostaDto>()
                ?? throw new InvalidOperationException("Contingência sem resposta.");
            await _repository.SalvarRespostaAsync(tentativa.Id, resposta, ct);
            // A cópia passa a estar no banco. Remover só após confirmação da gravação.
            File.Delete(path);
            _logger.LogInformation("Contingência da tentativa {Tentativa} recuperada no banco, sem reenvio ao Questor.", tentativa.Id);
        }
    }

}
