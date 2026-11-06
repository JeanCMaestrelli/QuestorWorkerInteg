namespace QuestorDashboard.Services;

public static class Apresentacao
{
    public static DateTime Agora => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "E. South America Standard Time");
    public static string Texto(string? value) => value switch
    {
        "IMPORTACAO" => "Importação", "EXCLUSAO" => "Exclusão", "CONCLUIDO" => "Concluído",
        "CONCLUIDO_COM_ERROS" => "Concluído com erros", "SEM_REGISTROS_APTOS" => "Sem registros aptos",
        "INTEGRADO" => "Integrado", "EXCLUIDO" => "Excluído", "INVALIDO" => "Inconsistente",
        "RECUSADO" => "Recusado", "INTERVENCAO" => "Requer atenção", "PREPARADO" => "Preparado",
        "PENDENTE" => "Pendente", "ENVIANDO" => "Em envio", "RESPOSTA_RECEBIDA" => "Resposta recebida",
        "RESULTADO_INCERTO" => "Resultado incerto", "PENDENTE_BANCO" => "Aguardando banco",
        "NENHUM_EXCLUIDO" => "Nenhum excluído", "SOLICITACAO" => "Solicitação", "CONFIRMACAO" => "Confirmação",
        "REJEITADO_SESSAO" => "Sessão rejeitada", "CANCELADO_ANTES_ENVIO" => "Cancelado antes do envio",
        _ => value?.Replace('_', ' ').ToLowerInvariant() ?? "—"
    };
    public static string Tom(string? value) => value switch
    {
        "CONCLUIDO" or "INTEGRADO" or "EXCLUIDO" => "success",
        "INVALIDO" or "RECUSADO" or "INTERVENCAO" or "RESULTADO_INCERTO" or "CONCLUIDO_COM_ERROS" => "danger",
        "ENVIANDO" or "RESPOSTA_RECEBIDA" => "info",
        _ => "warning"
    };
    public static string Data(DateTime? value) => value?.ToString("dd/MM/yyyy HH:mm:ss") ?? "—";
}
