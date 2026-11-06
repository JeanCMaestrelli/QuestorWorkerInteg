using Microsoft.EntityFrameworkCore;
using QuestorWorkerInteg;
using QuestorWorkerInteg.Context;
using QuestorWorkerInteg.DTOs;
using QuestorWorkerInteg.Jobs;
using QuestorWorkerInteg.QuestorAPI;
using QuestorWorkerInteg.Services;
using Serilog;
using Serilog.Events;
using System;
using System.Net;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("System", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Fatal)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(
        path: "logs/log-.txt",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 7,
        shared: false,
        restrictedToMinimumLevel: LogEventLevel.Information
    )
    .CreateLogger();

var builder = Host.CreateDefaultBuilder(args)
    .UseWindowsService()
    .ConfigureLogging(logging => logging.ClearProviders())
    .UseSerilog()
    .ConfigureAppConfiguration((context, configuration) =>
    {
        configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);
        configuration.AddEnvironmentVariables();
        if (args.Length > 0) configuration.AddCommandLine(args);
    })
    .ConfigureServices((context, services) =>
    {

        services.AddDbContext<ApiTeknisaDbContext>(options => options.UseMySql(
            context.Configuration.GetConnectionString("DefaultConnection"),
            new MySqlServerVersion(new Version(8, 0, 36))));

        var cookieContainer = new CookieContainer();

        services.AddSingleton(cookieContainer);
        services.AddHostedService<Worker>();
        services.AddSingleton<SchedulerQuestor>();
        services.AddSingleton<SchedulerLancamentosContabeis>();
        services.AddSingleton<SchedulerExclusaoLancamentosContabeis>();
        services.AddSingleton<ApiMethods>();
        services.AddScoped<JobIntegration>();
        services.AddScoped<JobLancamentoContabil>();
        services.AddScoped<JobExclusaoLancamentoContabil>();
        services.AddScoped<LancamentoContabilLayoutService>();
        services.AddScoped<ContaContabilRepository>();
        services.AddScoped<ILancamentoContabilRepository, LancamentoContabilRepository>();
        services.AddScoped<IExclusaoLancamentoContabilRepository, ExclusaoLancamentoContabilRepository>();
        services.AddScoped<IntegracaoControleRepository>();
        services.AddScoped<IntegracaoContingenciaService>();
        services.AddScoped<IntegracaoBancoService>();
        services.Configure<LoginQuestorSettings>(context.Configuration.GetSection("LoginQuestor"));
        services.Configure<QuestorEndPoints>(context.Configuration.GetSection("QuestorEndPoints"));

        string? baseUrl = context.Configuration["QuestorEndPoints:BaseUrl"] ?? "";

        services.AddHttpClient("QuestorClient", client =>
        {
            client.BaseAddress = new Uri(baseUrl);
        })
        .ConfigurePrimaryHttpMessageHandler(() =>
        {
            return new HttpClientHandler
            {
                CookieContainer = cookieContainer,
                UseCookies = true
            };
        });

});

var host = builder.Build();
await host.RunAsync();
