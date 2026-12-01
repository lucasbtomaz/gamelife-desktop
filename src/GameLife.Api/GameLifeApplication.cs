using gamelife_api.Context;
using gamelife_api.Importacao.Zerados;
using gamelife_api.Integracoes.Steam;
using gamelife_api.Services;
using gamelife_api.Services.Seguranca;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;

public static class GameLifeApplication
{
    public static WebApplication Criar(
        string[] args,
        Action<WebApplicationBuilder>? configurarBuilder = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(GameLifeApplication).Assembly.FullName,
            WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
        });

        builder.Services.AddControllers();
        builder.Services.AddScoped<BibliotecaService>();
        builder.Services.AddScoped<DashboardService>();
        builder.Services.AddScoped<PerfilService>();
        builder.Services.AddScoped<ConversaoPlataformasService>();
        builder.Services.TryAddSingleton<IArmazenamentoSegredos, ArmazenamentoSegredosEmMemoria>();
        builder.Services.AddHttpClient<ISteamWebApiClient, SteamWebApiClient>(client =>
        {
            client.BaseAddress = SteamWebApiClient.EnderecoApi;
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("GameLife/1.0");
        });
        builder.Services.AddScoped<ContasSteamService>();
        builder.Services.AddSingleton<TravaSincronizacaoSteam>();
        builder.Services.AddScoped<SincronizacaoSteamService>();
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<TravaImportacaoZerados>();
        builder.Services.AddScoped<ImportacaoZeradosService>();
        // As URLs da Steam carregam a chave na query string: nada de logar requisições HTTP.
        builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddCors(options =>
        {
            options.AddPolicy("PermitirTudo", politica =>
            {
                politica.AllowAnyOrigin()
                    .AllowAnyMethod()
                    .AllowAnyHeader();
            });
        });

        var connectionString = GameLifeStartup.ObterConnectionString(builder.Configuration);
        var provider = GameLifeStartup.ObterProvedor(builder.Configuration);
        builder.Services.AddDbContext<GameLifeDbContext>(options =>
        {
            if (provider == GameLifeStartup.ProvedorSqlite)
                options.UseSqlite(connectionString);
            else
                options.UseMySQL(connectionString);
        });

        configurarBuilder?.Invoke(builder);

        var app = builder.Build();
        app.UseCors("PermitirTudo");
        app.UseHttpsRedirection();
        app.UseAuthorization();
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.MapControllers();
        app.MapFallbackToFile("index.html");
        return app;
    }
}
