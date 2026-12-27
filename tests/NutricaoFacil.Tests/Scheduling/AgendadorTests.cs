using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using NutricaoFacil.Api.Controllers;
using NutricaoFacil.Api.Scheduling;

namespace NutricaoFacil.Tests.Scheduling;

public class AgendadorCalculoTests
{
    // 09:30 em Brasília = 12:30 UTC
    private static DateTime Utc(int dia, int hora, int minuto) => new(2026, 12, dia, hora, minuto, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("09:30", true)]
    [InlineData("9:30", true)]
    [InlineData("00:00", true)]
    [InlineData("23:59", true)]
    [InlineData("24:00", false)]
    [InlineData("09:60", false)]
    [InlineData("9h30", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void LerHorario_aceita_so_HHmm_valido(string? texto, bool valido)
    {
        Assert.Equal(valido, AgendadorCalculo.LerHorario(texto).HasValue);
    }

    [Fact]
    public void Antes_do_horario_nao_roda()
    {
        Assert.False(AgendadorCalculo.DevidaAgora("09:30", Utc(27, 12, 29), null, 30));
    }

    [Fact]
    public void No_horario_roda()
    {
        Assert.True(AgendadorCalculo.DevidaAgora("09:30", Utc(27, 12, 30), null, 30));
    }

    [Fact]
    public void Dentro_da_tolerancia_ainda_roda_se_nao_rodou_hoje()
    {
        Assert.True(AgendadorCalculo.DevidaAgora("09:30", Utc(27, 12, 59), null, 30));
    }

    [Fact]
    public void Passou_da_tolerancia_fica_para_o_dia_seguinte()
    {
        Assert.False(AgendadorCalculo.DevidaAgora("09:30", Utc(27, 13, 0), null, 30));
    }

    [Fact]
    public void Ja_rodou_hoje_nao_roda_de_novo()
    {
        Assert.False(AgendadorCalculo.DevidaAgora("09:30", Utc(27, 12, 31), "2026-12-27", 30));
    }

    [Fact]
    public void Rodou_ontem_roda_hoje()
    {
        Assert.True(AgendadorCalculo.DevidaAgora("09:30", Utc(27, 12, 31), "2026-12-26", 30));
    }

    [Fact]
    public void Dia_e_o_de_Brasilia_e_nao_o_UTC()
    {
        // 02:00 UTC de 28/12 ainda é 23:00 de 27/12 em Brasília
        Assert.Equal("2026-12-27", AgendadorCalculo.DiaBrasilia(Utc(28, 2, 0)));
        Assert.Equal("2026-12-28", AgendadorCalculo.DiaBrasilia(Utc(28, 3, 0)));
    }

    [Fact]
    public void Tarefa_das_21h_roda_as_21h_de_Brasilia()
    {
        // 21:00 em Brasília = 00:00 UTC do dia seguinte
        Assert.False(AgendadorCalculo.DevidaAgora("21:00", Utc(27, 23, 59), null, 30));
        Assert.True(AgendadorCalculo.DevidaAgora("21:00", Utc(28, 0, 0), null, 30));
    }

    [Fact]
    public void Horario_invalido_nunca_roda()
    {
        Assert.False(AgendadorCalculo.DevidaAgora("abc", Utc(27, 12, 30), null, 30));
    }

    [Fact]
    public void Tolerancia_zero_ou_negativa_vale_1_minuto()
    {
        Assert.True(AgendadorCalculo.DevidaAgora("09:30", Utc(27, 12, 30), null, 0));
        Assert.False(AgendadorCalculo.DevidaAgora("09:30", Utc(27, 12, 31), null, 0));
    }
}

public class AgendadorOptionsTests
{
    [Fact]
    public void Vem_desligado_por_padrao()
    {
        Assert.False(new AgendadorOptions().Habilitado);
    }

    [Fact]
    public void Lista_padrao_tem_os_seis_horarios_do_agendador_externo()
    {
        var tarefas = new AgendadorOptions().TarefasEfetivas;

        Assert.Equal(
            new[]
            {
                (AcoesAgendadas.LembreteDiario, "09:30"),
                (AcoesAgendadas.LembreteDiario, "12:00"),
                (AcoesAgendadas.FeedbackFimDoDia, "20:30"),
                (AcoesAgendadas.OfertasExpiradas, "10:00"),
                (AcoesAgendadas.Glp1Lembrete, "09:00"),
                (AcoesAgendadas.Glp1Alerta, "21:00")
            },
            tarefas.Select(t => (t.Acao!, t.Horario!)).ToArray());
    }

    [Fact]
    public void Toda_tarefa_padrao_tem_acao_conhecida_e_horario_valido()
    {
        foreach (var t in AgendadorOptions.TarefasPadrao)
        {
            Assert.Contains(t.Acao, AcoesAgendadas.Todas);
            Assert.NotNull(AgendadorCalculo.LerHorario(t.Horario));
        }
    }

    [Fact]
    public void Lista_configurada_substitui_a_padrao()
    {
        var opcoes = new AgendadorOptions
        {
            Tarefas = new List<TarefaAgendada> { new() { Acao = AcoesAgendadas.LembreteAgua, Horario = "15:00" } }
        };

        var unica = Assert.Single(opcoes.TarefasEfetivas);
        Assert.Equal(AcoesAgendadas.LembreteAgua, unica.Acao);
    }

    [Fact]
    public void Lista_configurada_vazia_volta_para_a_padrao()
    {
        var opcoes = new AgendadorOptions { Tarefas = new List<TarefaAgendada>() };
        Assert.Equal(AgendadorOptions.TarefasPadrao.Count, opcoes.TarefasEfetivas.Count);
    }
}

public class PublicoMensagensAutomaticasTests
{
    [Fact]
    public void Paciente_de_nutricionista_e_gerenciado()
    {
        var paciente = new BsonDocument { { "_id", "5511999990001" }, { "ProfessionalId", "nutri-123" } };
        Assert.True(PublicoMensagensAutomaticas.GerenciadoPorNutricionista(paciente));
    }

    [Fact]
    public void Usuario_autonomo_nao_e_gerenciado()
    {
        var paciente = new BsonDocument { { "_id", "5511999990002" }, { "ProfessionalId", "b2c_autonomous_user" } };
        Assert.False(PublicoMensagensAutomaticas.GerenciadoPorNutricionista(paciente));
    }

    [Fact]
    public void Sem_cadastro_ou_sem_profissional_nao_e_gerenciado()
    {
        Assert.False(PublicoMensagensAutomaticas.GerenciadoPorNutricionista(null));
        Assert.False(PublicoMensagensAutomaticas.GerenciadoPorNutricionista(new BsonDocument { { "_id", "x" } }));
        Assert.False(PublicoMensagensAutomaticas.GerenciadoPorNutricionista(new BsonDocument { { "_id", "x" }, { "ProfessionalId", BsonNull.Value } }));
    }

    [Fact]
    public void Parceiro_so_com_Partner_verdadeiro()
    {
        Assert.True(PublicoMensagensAutomaticas.Parceiro(new BsonDocument { { "_id", "x" }, { "Partner", true } }));
        Assert.False(PublicoMensagensAutomaticas.Parceiro(new BsonDocument { { "_id", "x" }, { "Partner", false } }));
        Assert.False(PublicoMensagensAutomaticas.Parceiro(new BsonDocument { { "_id", "x" }, { "Premium", true } }));
        Assert.False(PublicoMensagensAutomaticas.Parceiro(null));
    }

    [Fact]
    public void Premium_pago_sem_ser_parceiro_continua_no_publico()
    {
        // Quem paga por conta própria (Premium, sem Partner) recebe as mensagens
        var trial = new BsonDocument { { "_id", "5511999990003" }, { "Premium", true } };
        Assert.False(PublicoMensagensAutomaticas.Parceiro(trial));
    }
}

public class AgendadorHostedServiceTests : IClassFixture<NutricaoFacil.Tests.Smoke.ApiFactory>
{
    private readonly NutricaoFacil.Tests.Smoke.ApiFactory _factory;

    public AgendadorHostedServiceTests(NutricaoFacil.Tests.Smoke.ApiFactory factory) => _factory = factory;

    private static AgendadorHostedService Criar(bool habilitado, string? cronSecret)
    {
        var configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["CronSecret"] = cronSecret })
            .Build();

        return new AgendadorHostedService(
            new Microsoft.Extensions.DependencyInjection.ServiceCollection().BuildServiceProvider(),
            Microsoft.Extensions.Options.Options.Create(new AgendadorOptions { Habilitado = habilitado }),
            configuracao,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<AgendadorHostedService>.Instance);
    }

    [Fact]
    public async Task Desligado_termina_na_hora_sem_fazer_nada()
    {
        var servico = Criar(habilitado: false, cronSecret: "segredo");
        await servico.StartAsync(CancellationToken.None);

        await servico.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(servico.ExecuteTask!.IsCompletedSuccessfully);
        await servico.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Ligado_sem_CronSecret_nao_inicia()
    {
        var servico = Criar(habilitado: true, cronSecret: null);
        await servico.StartAsync(CancellationToken.None);

        await servico.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(servico.ExecuteTask!.IsCompletedSuccessfully);
        await servico.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void O_agendador_consegue_criar_o_WhatsAppController_e_o_servico_de_lembretes_GLP1()
    {
        // É assim que o agendador chama as rotas: cria o controller com as dependências do container
        using var escopo = _factory.Services.CreateScope();

        var controller = ActivatorUtilities.CreateInstance<WhatsAppController>(escopo.ServiceProvider);
        var glp1 = escopo.ServiceProvider.GetRequiredService<NutricaoFacil.Application.Services.Glp1.Glp1ReminderService>();

        Assert.NotNull(controller);
        Assert.NotNull(glp1);
    }

    [Fact]
    public void O_agendador_fica_registrado_no_host()
    {
        // O smoke test remove os IHostedService; aqui só se confere o registro da configuração
        var opcoes = _factory.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<AgendadorOptions>>().Value;
        Assert.False(opcoes.Habilitado);
    }
}
