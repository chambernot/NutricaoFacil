using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace NutricaoFacil.Tests.Smoke;

// Sobe a API inteira em memória, sem MongoDB, para provar que a montagem dos serviços (Program.cs) está completa
// e que as rotas e páginas da Nutrição Fácil continuam expostas.
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string ChaveMestre = "chave-mestre-teste";
    public const string SegredoAdmin = "segredo-admin-teste";
    public const string TokenVerificacao = "token-verificacao-teste";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSetting chega antes do Program.cs ler a configuração (ConfigureAppConfiguration chegaria tarde demais).
        // O MongoClient só conecta no primeiro uso; nenhum teste aqui chega ao banco.
        var configuracao = new Dictionary<string, string>
        {
            ["MongoDbSettings:ConnectionString"] = "mongodb://localhost:27017",
            ["MongoDbSettings:DatabaseName"] = "teste",
            ["GeminiApiKey"] = "chave-de-teste",
            ["MetaWhatsApp:AccessToken"] = "token-de-teste",
            ["MetaWhatsApp:PhoneNumberId"] = "123456",
            ["MetaWhatsApp:VerifyToken"] = TokenVerificacao,
            ["NutritionistDefaultKey"] = ChaveMestre,
            ["AdminSecret"] = SegredoAdmin,
            ["CronSecret"] = "segredo-cron-teste"
        };
        foreach (var (chave, valor) in configuracao)
        {
            builder.UseSetting(chave, valor);
        }

        builder.ConfigureServices(services =>
        {
            // Sem MongoDB nos testes: nenhum serviço em segundo plano sobe
            foreach (var d in services.Where(d => d.ServiceType == typeof(IHostedService)).ToList())
            {
                services.Remove(d);
            }
        });
    }
}

public class ApiHostSmokeTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    private static async Task EsperarAsync(HttpStatusCode esperado, HttpResponseMessage resposta)
    {
        if (resposta.StatusCode == esperado) return;
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.Fail($"Esperava {(int)esperado} {esperado}, veio {(int)resposta.StatusCode} {resposta.StatusCode}. Corpo: {corpo[..Math.Min(1500, corpo.Length)]}");
    }

    public ApiHostSmokeTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public void Todos_os_controllers_sao_criaveis_pelo_container()
    {
        var controllers = typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract && t.IsPublic)
            .ToList();

        Assert.True(controllers.Count == 14, $"Esperava 14 controllers da Nutrição Fácil (13 migrados + NutritionController aparado), achei {controllers.Count}: {string.Join(", ", controllers.Select(c => c.Name))}");

        using var scope = _factory.Services.CreateScope();
        foreach (var tipo in controllers)
        {
            var instancia = ActivatorUtilities.CreateInstance(scope.ServiceProvider, tipo);
            Assert.NotNull(instancia);
        }
    }

    [Fact]
    public async Task Health_responde_ok()
    {
        var resposta = await _factory.CreateClient().GetAsync("/api/health");

        await EsperarAsync(HttpStatusCode.OK, resposta);
        Assert.Contains("\"status\":\"ok\"", await resposta.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/api/whatsapp/webhook", "get")]
    [InlineData("/api/whatsapp/webhook", "post")]
    [InlineData("/api/whatsapp/ir-para-pagamento", "get")]
    [InlineData("/api/whatsapp/infinitepay-webhook", "post")]
    [InlineData("/api/whatsapp/infinitepay-webhook/{token}", "post")]
    [InlineData("/api/whatsapp/send-daily-reminders", "post")]
    [InlineData("/api/whatsapp/send-water-reminders", "post")]
    [InlineData("/api/whatsapp/send-end-of-day-feedback", "post")]
    [InlineData("/api/whatsapp/send-trial-reminders", "post")]
    [InlineData("/api/whatsapp/send-expired-offers", "post")]
    [InlineData("/api/whatsapp/broadcast-novidade", "post")]
    [InlineData("/api/whatsapp/send-glp1-reminders", "post")]
    [InlineData("/api/nutritionist/verify-key", "get")]
    [InlineData("/api/nutritionist/patients", "get")]
    [InlineData("/api/nutritionist/patient-logs/{phone}", "get")]
    [InlineData("/api/nutritionist/glp1/{phone}", "get")]
    [InlineData("/api/nutritionist/glp1/{phone}/alerts/{id}/seen", "post")]
    [InlineData("/api/admin/users", "get")]
    [InlineData("/api/admin/users/send-template", "post")]
    [InlineData("/api/patient/dashboard", "get")]
    [InlineData("/api/nutrition/log-meal", "post")]
    [InlineData("/api/nutrition/daily-status/{userId}", "get")]
    [InlineData("/api/health", "get")]
    public async Task Rota_da_Nutricao_Facil_aparece_no_swagger(string rota, string verbo)
    {
        var json = await _factory.CreateClient().GetStringAsync("/swagger/v1/swagger.json");
        using var doc = JsonDocument.Parse(json);
        var paths = doc.RootElement.GetProperty("paths");

        // O Swagger mantém a caixa do nome do controller (api/WhatsApp/...); o roteamento do ASP.NET não diferencia
        var encontrada = paths.EnumerateObject().FirstOrDefault(p => string.Equals(p.Name, rota, StringComparison.OrdinalIgnoreCase));

        Assert.True(encontrada.Value.ValueKind == JsonValueKind.Object, $"Rota ausente no Swagger: {rota}");
        Assert.True(encontrada.Value.TryGetProperty(verbo, out _), $"{verbo.ToUpperInvariant()} ausente em {rota}");
    }

    [Theory]
    [InlineData("/", "Portal da Nutricionista")]
    [InlineData("/index.html", "Portal da Nutricionista")]
    [InlineData("/admin.html", "")]
    [InlineData("/paciente.html", "")]
    [InlineData("/parceiros.html", "")]
    [InlineData("/politica-privacidade.html", "")]
    public async Task Paginas_html_sao_servidas(string caminho, string trecho)
    {
        var resposta = await _factory.CreateClient().GetAsync(caminho);

        await EsperarAsync(HttpStatusCode.OK, resposta);
        Assert.StartsWith("text/html", resposta.Content.Headers.ContentType?.MediaType is { } t ? t : "");
        if (trecho.Length > 0)
        {
            Assert.Contains(trecho, await resposta.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Verificacao_do_webhook_com_token_certo_devolve_o_challenge()
    {
        var url = $"/api/whatsapp/webhook?hub.mode=subscribe&hub.verify_token={ApiFactory.TokenVerificacao}&hub.challenge=desafio123";

        var resposta = await _factory.CreateClient().GetAsync(url);

        await EsperarAsync(HttpStatusCode.OK, resposta);
        Assert.Equal("desafio123", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Verificacao_do_webhook_com_token_errado_responde_403()
    {
        // Sem autenticação registrada, Forbid() daria 500; o controller responde 403 direto
        var resposta = await _factory.CreateClient().GetAsync("/api/whatsapp/webhook?hub.mode=subscribe&hub.verify_token=errado&hub.challenge=x");

        await EsperarAsync(HttpStatusCode.Forbidden, resposta);
    }

    [Fact]
    public async Task Painel_do_dono_recusa_chamada_sem_o_segredo()
    {
        var resposta = await _factory.CreateClient().GetAsync("/api/admin/users");

        await EsperarAsync(HttpStatusCode.Unauthorized, resposta);
    }

[Fact]
    public async Task Portal_da_nutricionista_valida_a_chave_mestre()
    {
        var cliente = _factory.CreateClient();

        // Sem o cabeçalho, a validação de modelo do ASP.NET responde 400 (igual ao LabelWise)
        await EsperarAsync(HttpStatusCode.BadRequest, await cliente.GetAsync("/api/nutritionist/verify-key"));

        var req = new HttpRequestMessage(HttpMethod.Get, "/api/nutritionist/verify-key");
        req.Headers.Add("X-Nutri-Key", ApiFactory.ChaveMestre);
        await EsperarAsync(HttpStatusCode.OK, await cliente.SendAsync(req));
    }

    [Fact]
    public async Task Crons_recusam_chamada_com_segredo_errado()
    {
        var cliente = _factory.CreateClient();

        foreach (var rota in new[] { "send-daily-reminders", "send-water-reminders", "send-end-of-day-feedback", "send-trial-reminders", "send-expired-offers" })
        {
            var req = new HttpRequestMessage(HttpMethod.Post, $"/api/whatsapp/{rota}");
            req.Headers.Add("X-Cron-Secret", "segredo-errado");
            await EsperarAsync(HttpStatusCode.Unauthorized, await cliente.SendAsync(req));
        }
    }

    [Fact]
    public async Task Cron_do_Modo_GLP1_exige_o_tipo()
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/whatsapp/send-glp1-reminders");
        req.Headers.Add("X-Cron-Secret", "segredo-cron-teste");

        // Segredo certo, sem ?tipo= : 400 (nada é enviado)
        await EsperarAsync(HttpStatusCode.BadRequest, await _factory.CreateClient().SendAsync(req));
    }
}