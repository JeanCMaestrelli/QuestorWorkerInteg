using NCrontab;
using QuestorWorkerInteg.Jobs;
using System.Timers;

namespace QuestorWorkerInteg.Services;

public sealed class SchedulerLancamentosContabeis : IDisposable
{
    private readonly System.Timers.Timer _timer = new(1000);
    private readonly CrontabSchedule _schedule;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SchedulerLancamentosContabeis> _logger;
    private readonly object _lock = new();
    private DateTime _nextRun;
    private bool _jobRunning;
    private bool _started;
    private bool _disposed;
    private CancellationToken _stoppingToken;

    public SchedulerLancamentosContabeis(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<SchedulerLancamentosContabeis> logger)
    {
        var cron = configuration["Schedulers:TriggerLancamentosContabeis"];
        if (string.IsNullOrWhiteSpace(cron))
        {
            throw new InvalidOperationException("Schedulers:TriggerLancamentosContabeis não foi configurado.");
        }

        _schedule = CrontabSchedule.Parse(cron);
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public void Start(CancellationToken stoppingToken = default)
    {
        lock (_lock)
        {
            if (_started || _disposed)
            {
                return;
            }

            _nextRun = _schedule.GetNextOccurrence(DateTime.Now);
            _stoppingToken = stoppingToken;
            _jobRunning = true;
            _timer.Elapsed += TimerElapsed;
            _timer.Start();
            _started = true;
        }

        _logger.LogInformation("Agendamento de lançamentos contábeis iniciado.");
        _logger.LogInformation("Próxima execução: {NextRun}.",_nextRun);

        _ = ExecuteScheduledTaskAsync();
    }

    private void TimerElapsed(object? sender, ElapsedEventArgs e)
    {
        lock (_lock)
        {
            if (_disposed || DateTime.Now < _nextRun)
            {
                return;
            }

            if (_jobRunning)
            {
                _nextRun = _schedule.GetNextOccurrence(DateTime.Now);
                _logger.LogWarning("A importação anterior ainda está ativa; próxima execução: {NextRun}.", _nextRun);
                return;
            }

            _jobRunning = true;
            _nextRun = _schedule.GetNextOccurrence(DateTime.Now);
        }

        _ = ExecuteScheduledTaskAsync();
    }

    private async Task ExecuteScheduledTaskAsync()
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var job = scope.ServiceProvider.GetRequiredService<JobLancamentoContabil>();

            _logger.LogInformation("Importação de lançamentos iniciada.");
            await job.ExecuteAsync(_stoppingToken);
            
        }
        catch (OperationCanceledException) when (_stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Importação de lançamentos interrompida pelo encerramento do worker.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex.GetBaseException().Message);
        }
        finally
        {
            lock (_lock)
            {
                _jobRunning = false;
            }
            _logger.LogInformation("Importação de lançamentos concluída. Próxima execução: {NextRun}.", _nextRun);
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
