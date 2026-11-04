using QuestorWorkerInteg.QuestorAPI;
using QuestorWorkerInteg.Services;

namespace QuestorWorkerInteg
{
    public class Worker : BackgroundService
    {
        private readonly ILogger<Worker> _logger;
        private readonly SchedulerQuestor _schedulerQuestor;
        private readonly SchedulerLancamentosContabeis _schedulerLancamentosContabeis;
        private readonly ApiMethods _apiMethods;

        public Worker(
            ILogger<Worker> logger,
            SchedulerQuestor schedulerQuestor,
            SchedulerLancamentosContabeis schedulerLancamentosContabeis,
            ApiMethods apiMethods)
        {
            _logger = logger;
            _schedulerQuestor = schedulerQuestor;
            _schedulerLancamentosContabeis = schedulerLancamentosContabeis;
            _apiMethods = apiMethods;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Worker iniciado.");
            _logger.LogInformation("Autenticação do Questor iniciada.");

            var login = await _apiMethods.LoginAsync(stoppingToken);
            if (login.IsOk)
            {
                _logger.LogInformation("Autenticação do Questor concluída.");
            }
            else
            {
                _logger.LogError("Falha na autenticação inicial do Questor: {Error}", login.Error);
            }

            //_schedulerQuestor.Start();
            _schedulerLancamentosContabeis.Start(stoppingToken);

            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("Worker encerrado.");
            }
        }
    }
}
