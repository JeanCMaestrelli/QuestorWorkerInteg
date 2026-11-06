using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Server.IISIntegration;
using Microsoft.EntityFrameworkCore;
using QuestorDashboard.Services;
using QuestorWorkerInteg.Context;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true)
    .AddEnvironmentVariables().AddCommandLine(args);
var connection = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connection))
    throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection no Dashboard.");
builder.Services.AddDbContext<ApiTeknisaDbContext>(o => o.UseMySql(connection,
    new MySqlServerVersion(new Version(8, 0, 36))));
builder.Services.AddScoped<PainelRepository>();
builder.Services.AddScoped<MapeamentoRepository>();
builder.Services.AddAuthentication(IISDefaults.AuthenticationScheme);
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.AddPolicy("EditarMapeamento", p => p.RequireAuthenticatedUser().RequireAssertion(context =>
        (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Dashboard:AcessoLocalDesenvolvimento"))
        || (builder.Configuration.GetSection("Dashboard:GruposEditores").Get<string[]>() ?? [])
            .Any(group => !string.IsNullOrWhiteSpace(group) && context.User.IsInRole(group))));
});
builder.Services.AddRazorPages(o => o.Conventions.AuthorizePage("/Contas/Editar", "EditarMapeamento"));
builder.Services.Configure<RequestLocalizationOptions>(o =>
{
    var culture = new CultureInfo("pt-BR");
    o.DefaultRequestCulture = new(culture);
    o.SupportedCultures = [culture]; o.SupportedUICultures = [culture];
});
var app = builder.Build();
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/Erro"); app.UseHsts(); }
app.UseStatusCodePagesWithReExecute("/Status/{0}");
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRequestLocalization();
app.UseRouting();
app.UseAuthentication();
// Acesso facilitado somente em Development. Produção usa a identidade Windows do IIS.
app.Use(async (context, next) =>
{
    if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Dashboard:AcessoLocalDesenvolvimento"))
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Desenvolvimento local")], "Development"));
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    await next();
});
app.UseAuthorization();
app.MapRazorPages();
app.Run();
