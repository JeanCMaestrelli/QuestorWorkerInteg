using NCrontab;
using QuestorWorkerInteg.Jobs;
using System.Timers;

namespace QuestorWorkerInteg.Services;

public sealed class SchedulerExclusaoLancamentosContabeis : IDisposable
{
    private readonly System.Timers.Timer _timer = new(1000);
    private readonly object _lock = new();
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SchedulerExclusaoLancamentosContabeis> _logger;
    private CrontabSchedule? _schedule;
    private DateTime _nextRun;
    private bool _started;
    private bool _stopping;
    private bool _disposed;
    private Task _runningTask = Task.CompletedTask;
    private CancellationToken _stoppingToken;

    public SchedulerExclusaoLancamentosContabeis(IServiceProvider serviceProvider, IConfiguration configuration,
        ILogger<SchedulerExclusaoLancamentosContabeis> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    public void Start(CancellationToken stoppingToken)
    {
        lock (_lock)
        {
            if (_started || _stopping || _disposed || stoppingToken.IsCancellationRequested) return;
            if (!_configuration.GetValue<bool>("ExclusaoLancamentosContabeis:Ativo"))
            {
                _logger.LogInformation("Agendamento de exclusão desativado.");
                return;
            }
            var cron = _configuration["Schedulers:TriggerExclusaoLancamentosContabeis"]
                ?? throw new InvalidOperationException("Cron de exclusão não configurado.");
            _schedule = CrontabSchedule.Parse(cron);
            _nextRun = _schedule.GetNextOccurrence(DateTime.Now);
            _stoppingToken = stoppingToken;
            _started = true;
            _timer.Elapsed += TimerElapsed;
            _timer.Start();
            if (_configuration.GetValue<bool>("ExclusaoLancamentosContabeis:ExecutarAoIniciar"))
                _runningTask = Task.Run(ExecuteScheduledTaskAsync);
            _logger.LogInformation("Agendamento de exclusão iniciado. Próxima execução: {NextRun}.", _nextRun);
        }
    }

    private void TimerElapsed(object? sender, ElapsedEventArgs e)
    {
        lock (_lock)
        {
            if (_disposed || _stopping || _stoppingToken.IsCancellationRequested || DateTime.Now < _nextRun) return;
            _nextRun = _schedule!.GetNextOccurrence(DateTime.Now);
            if (!_runningTask.IsCompleted)
            {
                _logger.LogWarning("A exclusão anterior ainda está ativa; próxima execução: {NextRun}.", _nextRun);
                return;
            }
            _runningTask = Task.Run(ExecuteScheduledTaskAsync);
        }
    }

    private async Task ExecuteScheduledTaskAsync()
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            _logger.LogInformation("Exclusão de lançamentos iniciada.");
            await scope.ServiceProvider.GetRequiredService<JobExclusaoLancamentoContabil>().ExecuteAsync(_stoppingToken);
        }
        catch (OperationCanceledException) when (_stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Exclusão interrompida pelo encerramento do worker.");
        }
        catch (IntegracaoLoteException ex)
        {
            _logger.LogError("Lote {Lote}, operação {Tipo}: {Erro}", ex.LoteId, ex.Tipo, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError("Falha na exclusão: {Erro}.", ex.GetBaseException().Message);
        }
        finally { _logger.LogInformation("Exclusão finalizada."); }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Task runningTask;
        lock (_lock)
        {
            _stopping = true;
            if (!_disposed) _timer.Stop();
            runningTask = _runningTask;
        }
        await runningTask.WaitAsync(cancellationToken);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            _stopping = true;
            _timer.Stop();
            _timer.Elapsed -= TimerElapsed;
            _timer.Dispose();
        }
    }
}
