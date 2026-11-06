namespace QuestorWorkerInteg.DTOs;

public sealed record IntegracaoRespostaDto(int HttpStatusCode, bool SessaoExpirada, string Conteudo);

public sealed record IntegracaoContingenciaDto(
    long LoteId, long TentativaId, IntegracaoRespostaDto Resposta, DateTime SalvoEm);
