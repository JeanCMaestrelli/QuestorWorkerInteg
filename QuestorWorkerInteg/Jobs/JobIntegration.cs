using QuestorWorkerInteg.QuestorAPI;

namespace QuestorWorkerInteg.Jobs
{
    public class JobIntegration
    {
        private readonly ILogger<JobIntegration> _logger;
        private readonly ApiMethods _apiMethods;

        public JobIntegration(ILogger<JobIntegration> logger, ApiMethods apiMethods)
        {
            _logger = logger;
            _apiMethods = apiMethods;
        }

        public async Task ExecuteAsync()
        {
            _logger.LogInformation("Sincronização das contas contábeis iniciada.");

            var contas = await _apiMethods.GetQuestorContaContabilAsync(0);
            if (!contas.IsOk)
            {
                _logger.LogError("Falha na sincronização das contas contábeis: {Error}", contas.Error);
                return;
            }

            _logger.LogInformation("Sincronização das contas contábeis concluída.");
        }
    }
}
