using Microsoft.OpenApi.Models;
using NutricaoFacil.Application;
using NutricaoFacil.Infrastructure.Extensions;

Console.WriteLine("========================================");
Console.WriteLine("Nutrição Fácil API - Starting...");
Console.WriteLine("========================================");

try
{
    var builder = WebApplication.CreateBuilder(args);
    Console.WriteLine($"Environment: {builder.Environment.EnvironmentName}");

    // CORS
    builder.Services.AddCors(options =>
    {
        if (builder.Environment.IsDevelopment())
        {
            // Em desenvolvimento, permite qualquer origem (para Swagger e testes)
            options.AddPolicy("DefaultCorsPolicy", policy =>
            {
                policy.AllowAnyOrigin()
                      .AllowAnyHeader()
                      .AllowAnyMethod();
            });
            Console.WriteLine("CORS: Configured for Development (Allow Any Origin)");
        }
        else
        {
            // Em produção, usa origins específicas
            var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? new string[] { };
            options.AddPolicy("DefaultCorsPolicy", policy =>
            {
                policy.WithOrigins(corsOrigins)
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowCredentials();
            });
            Console.WriteLine($"CORS: Configured for Production (Allowed Origins: {string.Join(", ", corsOrigins)})");
        }
    });

    var applicationInsightsConnectionString =
        builder.Configuration["ApplicationInsights:ConnectionString"]
        ?? builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"];

    if (!string.IsNullOrWhiteSpace(applicationInsightsConnectionString))
    {
        builder.Services.AddApplicationInsightsTelemetry(options =>
        {
            options.ConnectionString = applicationInsightsConnectionString;
        });

        Console.WriteLine("Application Insights: enabled");
    }
    else
    {
        Console.WriteLine("Application Insights: disabled (no connection string configured)");
    }

    // Aplicação (INutritionService, Modo GLP-1) e Infraestrutura (MongoDB, IA, WhatsApp)
    builder.Services.AddApplicationServices(builder.Configuration);
    builder.Services.AddInfrastructureServices(builder.Configuration);

    builder.Services.AddControllers();

    // Agendador interno das mensagens automáticas (substitui o agendador externo). Desligado por padrão: Agendador:Habilitado
    builder.Services.Configure<NutricaoFacil.Api.Scheduling.AgendadorOptions>(
        builder.Configuration.GetSection(NutricaoFacil.Api.Scheduling.AgendadorOptions.SectionName));
    builder.Services.AddHostedService<NutricaoFacil.Api.Scheduling.AgendadorHostedService>();

    // Cliente HTTP nomeado usado nas chamadas ao Gemini pelos controllers
    builder.Services.AddHttpClient("Gemini");

    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(cfg =>
    {
        cfg.SwaggerDoc("v1", new OpenApiInfo { Title = "Nutrição Fácil API", Version = "v1" });
        cfg.CustomSchemaIds(type => type.FullName?.Replace('+', '.') ?? type.Name);
    });

    var app = builder.Build();
    Console.WriteLine("Application built successfully!");

    if (app.Environment.IsDevelopment())
    {
        Console.WriteLine("Running in Development mode");
        app.UseDeveloperExceptionPage();
    }

    app.UseCors("DefaultCorsPolicy");

    // Páginas do portal da nutricionista, painel do dono, página do paciente e página comercial (wwwroot)
    app.UseDefaultFiles();
    app.UseStaticFiles();

    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Nutrição Fácil API v1");
        c.RoutePrefix = "swagger";
    });

    app.UseRouting();
    app.MapControllers();

    Console.WriteLine("========================================");
    Console.WriteLine("Nutrição Fácil API is ready!");
    Console.WriteLine($"Environment: {app.Environment.EnvironmentName}");
    Console.WriteLine("========================================");

    app.Run();
}
catch (Exception ex)
{
    Console.WriteLine($"Fatal error: {ex.Message}");
    if (ex.InnerException != null)
    {
        Console.WriteLine($"Inner exception: {ex.InnerException.Message}");
        Console.WriteLine($"Inner StackTrace: {ex.InnerException.StackTrace}");
    }
    Console.WriteLine($"StackTrace: {ex.StackTrace}");
    Environment.Exit(1);
}

// Permite que os testes de fumaça (WebApplicationFactory) subam a API em memória
public partial class Program { }
