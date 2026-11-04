using QuestorWorkerInteg.QuestorAPI;
using QuestorWorkerInteg.Services;

namespace QuestorWorkerInteg
{
    public class Worker : BackgroundService
    {
        private readonly ILogger<Worker> _logger;
        private readonly SchedulerQuestor _schedulerQuestor;
        private readonly SchedulerLancamentosContabeis _schedulerLancamentosContabeis;
        private readonly SchedulerExclusaoLancamentosContabeis _schedulerExclusaoLancamentosContabeis;
        private readonly ApiMethods _apiMethods;

        public Worker(
            ILogger<Worker> logger,
            SchedulerQuestor schedulerQuestor,
            SchedulerLancamentosContabeis schedulerLancamentosContabeis,
            SchedulerExclusaoLancamentosContabeis schedulerExclusaoLancamentosContabeis,
            ApiMethods apiMethods)
        {
            _logger = logger;
            _schedulerQuestor = schedulerQuestor;
            _schedulerLancamentosContabeis = schedulerLancamentosContabeis;
            _schedulerExclusaoLancamentosContabeis = schedulerExclusaoLancamentosContabeis;
            _apiMethods = apiMethods;
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            try
            {
                // Interrompe novos agendamentos e aguarda o lote antes de cancelar seu token.
                await Task.WhenAll(
                    _schedulerLancamentosContabeis.StopAsync(cancellationToken),
                    _schedulerExclusaoLancamentosContabeis.StopAsync(cancellationToken));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning("O prazo de encerramento terminou antes das tarefas finalizarem; confira os estados pendentes na próxima execução.");
            }
            finally
            {
                await base.StopAsync(cancellationToken);
            }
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
            //_schedulerLancamentosContabeis.Start(stoppingToken);
            _schedulerExclusaoLancamentosContabeis.Start(stoppingToken);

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
