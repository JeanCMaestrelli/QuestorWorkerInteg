using NCrontab;
using QuestorWorkerInteg.Jobs;
using System.Timers;

namespace QuestorWorkerInteg.Services
{
    public sealed class SchedulerQuestor : IDisposable
    {
        private readonly System.Timers.Timer _timer = new(1000);
        private readonly CrontabSchedule _schedule;
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<SchedulerQuestor> _logger;
        private readonly object _lock = new();
        private DateTime _nextRun;
        private bool _taskRunning;
        private bool _started;
        private bool _disposed;

        public SchedulerQuestor(
            IServiceProvider serviceProvider,
            IConfiguration config,
            ILogger<SchedulerQuestor> logger)
        {
            var cronExpression = config["Schedulers:TriggerQuestor"];
            if (string.IsNullOrWhiteSpace(cronExpression))
            {
                throw new InvalidOperationException("Schedulers:TriggerQuestor não foi configurado.");
            }

            _schedule = CrontabSchedule.Parse(cronExpression);
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        public void Start()
        {
            lock (_lock)
            {
                if (_started || _disposed)
                {
                    return;
                }

                _nextRun = _schedule.GetNextOccurrence(DateTime.Now);
                _timer.Elapsed += TimerElapsed;
                _timer.Start();
                _started = true;
            }

            _logger.LogInformation("Agendamento diário iniciado. Próxima execução: {NextRun}.", _nextRun);
        }

        private void TimerElapsed(object? sender, ElapsedEventArgs e)
        {
            lock (_lock)
            {
                if (_disposed || DateTime.Now < _nextRun)
                {
                    return;
                }

                if (_taskRunning)
                {
                    _nextRun = _schedule.GetNextOccurrence(DateTime.Now);
                    _logger.LogWarning("A execução anterior ainda está ativa; este horário foi ignorado. Próxima execução: {NextRun}.", _nextRun);
                    return;
                }

                _taskRunning = true;
                _nextRun = _schedule.GetNextOccurrence(DateTime.Now);
            }

            _ = ExecuteScheduledTaskAsync();
        }

        private async Task ExecuteScheduledTaskAsync()
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var job = scope.ServiceProvider.GetRequiredService<JobIntegration>();

                _logger.LogInformation("Tarefa agendada iniciada às {Time}.", DateTime.Now);
                await job.ExecuteAsync();
                _logger.LogInformation("Tarefa agendada concluída. Próxima execução: {NextRun}.", _nextRun);
            }
            catch (Exception ex)
            {
                _logger.LogError("Falha na tarefa agendada: {Error}", ex.GetBaseException().Message);
            }
            finally
            {
                lock (_lock)
                {
                    _taskRunning = false;
                }
            }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _timer.Stop();
                _timer.Elapsed -= TimerElapsed;
                _timer.Dispose();
            }
        }
    }
}

