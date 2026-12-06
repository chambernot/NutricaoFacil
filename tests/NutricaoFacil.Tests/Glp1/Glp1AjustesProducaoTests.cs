using NutricaoFacil.Application.Services.Glp1;
using NutricaoFacil.Application.Services.Nutrition;
using NutricaoFacil.Domain.Entities.Glp1;
using NutricaoFacil.Shared.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace NutricaoFacil.Tests.Glp1;

// Ajustes antes de produção: "glp1 atualizar", metas pelo peso novo e feedback de fim de dia
public class Glp1AjustesProducaoTests
{
    private const string Telefone = "5511999990000";
    private const string ForaDaLista = "5521977776666";

    private readonly FakeGlp1Repository _repository = new();
    private readonly FakeWhatsAppSender _sender = new();
    private readonly Glp1Options _options = new() { AllowedPhones = new[] { Telefone } };

    private Glp1WhatsAppHandler Handler() =>
        new(_repository, _sender, new Glp1GoalCalculator(_options), Options.Create(_options), NullLogger<Glp1WhatsAppHandler>.Instance);

    private string UltimaMensagem => _sender.Mensagens[^1].Texto;

    private Glp1Profile ModoAtivo()
    {
        _repository.Perfil = new Glp1Profile
        {
            Id = Telefone,
            Enabled = true,
            ConsentAt = new DateTime(2026, 10, 29, 15, 0, 0, DateTimeKind.Utc),
            ConsentVersion = "glp1-v1",
            HasMedicalFollowUp = true,
            Medication = "Semaglutida",
            Dose = "0,5 mg",
            InjectionWeekday = 1,
            HeightCm = 165,
            Sex = "Feminino",
            ProteinTargetG = 86,
            CalorieFloorKcal = 1200,
            WaterTargetMl = 2520
        };
        return _repository.Perfil;
    }

    // ================================================================ glp1 atualizar

    [Fact]
    public async Task Atualizar_RefazMedicamentoDoseEDia_SemConsentimentoNemPeso()
    {
        var perfil = ModoAtivo();
        var handler = Handler();

        Assert.True(await handler.TryHandleAsync(Telefone, "glp1 atualizar"));
        Assert.Equal(Glp1ActivationSteps.Medicamento, perfil.ActivationStep);
        Assert.Contains(Glp1WhatsAppHandler.PerguntaMedicamento, UltimaMensagem);

        Assert.True(await handler.TryHandleAsync(Telefone, "2"));
        Assert.True(await handler.TryHandleAsync(Telefone, "5 mg"));
        Assert.True(await handler.TryHandleAsync(Telefone, "4"));

        Assert.Null(perfil.ActivationStep);
        Assert.True(perfil.Enabled);
        Assert.Equal("Tirzepatida", perfil.Medication);
        Assert.Equal("5 mg", perfil.Dose);
        Assert.Equal(3, perfil.InjectionWeekday);
        Assert.Equal(86, perfil.ProteinTargetG);                                     // metas mantidas
        Assert.Equal(new DateTime(2026, 10, 29, 15, 0, 0, DateTimeKind.Utc), perfil.ConsentAt); // consentimento mantido
        Assert.StartsWith(Glp1WhatsAppHandler.RespostaAtualizacaoConcluida, UltimaMensagem);
        Assert.DoesNotContain(_sender.Mensagens, m => m.Texto.Contains("Você autoriza"));
        Assert.DoesNotContain(_sender.Mensagens, m => m.Texto.Contains("peso, altura e sexo"));
        Assert.Empty(_repository.Pesos);
    }

    [Theory]
    [InlineData("cancelar")]
    [InlineData("sair glp1")]
    public async Task Atualizar_Cancelar_MantemOsDados(string texto)
    {
        var perfil = ModoAtivo();
        var handler = Handler();

        await handler.TryHandleAsync(Telefone, "glp1 atualizar");
        Assert.True(await handler.TryHandleAsync(Telefone, texto));

        Assert.NotNull(_repository.Perfil);       // na ativação, cancelar apagaria o perfil
        Assert.Null(perfil.ActivationStep);
        Assert.True(perfil.Enabled);
        Assert.Equal("Semaglutida", perfil.Medication);
        Assert.Equal(Glp1WhatsAppHandler.RespostaAtualizacaoCancelada, UltimaMensagem);
    }

    [Fact]
    public async Task Atualizar_RespostaInvalida_RepeteAPergunta()
    {
        var perfil = ModoAtivo();
        var handler = Handler();

        await handler.TryHandleAsync(Telefone, "glp1 atualizar");
        Assert.True(await handler.TryHandleAsync(Telefone, "9"));

        Assert.Equal(Glp1ActivationSteps.Medicamento, perfil.ActivationStep);
        Assert.Contains("Ex.: 1", UltimaMensagem);
    }

    [Fact]
    public async Task Atualizar_SemModo_AvisaQueNaoEstaAtivo()
    {
        Assert.True(await Handler().TryHandleAsync(Telefone, "glp1 atualizar"));
        Assert.Equal(Glp1WhatsAppHandler.RespostaNaoAtivo, UltimaMensagem);
        Assert.Null(_repository.Perfil);
    }

    [Fact]
    public async Task CancelarNaPrimeiraAtivacao_ContinuaApagandoTudo()
    {
        var handler = Handler();
        await handler.TryHandleAsync(Telefone, "glp1");
        await handler.TryHandleAsync(Telefone, "sim");

        Assert.True(await handler.TryHandleAsync(Telefone, "cancelar"));

        Assert.Null(_repository.Perfil);
        Assert.Equal(Glp1WhatsAppHandler.RespostaAtivacaoCancelada, UltimaMensagem);
    }

    [Fact]
    public async Task Atualizar_ForaDaLista_NaoFazNada()
    {
        Assert.False(await Handler().TryHandleAsync(ForaDaLista, "glp1 atualizar"));
        Assert.Empty(_sender.Mensagens);
    }

    // ================================================================ metas pelo peso novo

    [Fact]
    public async Task PesoNovo_RecalculaMetas()
    {
        var perfil = ModoAtivo();

        var texto = await Handler().AtualizarMetasPorPesoAsync(Telefone, 80m);

        Assert.Equal(96, perfil.ProteinTargetG);   // 80 × 1,2
        Assert.Equal(2800, perfil.WaterTargetMl);  // 80 × 35
        Assert.Equal(1200, perfil.CalorieFloorKcal);
        Assert.NotNull(texto);
        Assert.Contains("🥩 proteína 96 g/dia", texto);
        Assert.Contains("💧 água 2,8 L/dia", texto);
    }

    [Fact]
    public async Task PesoIgual_NaoMudaNemAcrescentaTexto()
    {
        ModoAtivo();
        Assert.Null(await Handler().AtualizarMetasPorPesoAsync(Telefone, 72m)); // 72 kg = 86 g e 2.520 ml
    }

    [Theory]
    [InlineData(5)]
    [InlineData(500)]
    public async Task PesoForaDaFaixa_Ignorado(double peso)
    {
        var perfil = ModoAtivo();

        Assert.Null(await Handler().AtualizarMetasPorPesoAsync(Telefone, (decimal)peso));
        Assert.Equal(86, perfil.ProteinTargetG);
    }

    [Fact]
    public async Task PesoNovo_SemModoOuForaDaLista_Nulo()
    {
        Assert.Null(await Handler().AtualizarMetasPorPesoAsync(Telefone, 80m));

        ModoAtivo().Enabled = false;
        Assert.Null(await Handler().AtualizarMetasPorPesoAsync(Telefone, 80m));

        Assert.Null(await Handler().AtualizarMetasPorPesoAsync(ForaDaLista, 80m));
    }

    // ================================================================ feedback de fim de dia

    private static readonly DateTime Noite = new(2026, 11, 2, 23, 0, 0, DateTimeKind.Utc); // 20h de Brasília

    private static Glp1DayContext Dia(decimal proteina, int calorias, int refeicoes) =>
        new(86, 1200, 2520, proteina, calorias, refeicoes, 1500, Noite);

    [Fact]
    public void FimDoDia_MostraProteinaAguaERefeicoesSemFaltaramKcal()
    {
        var texto = WhatsAppMealResponseFormatter.FormatarFimDoDiaGlp1(Dia(60, 1400, 3));

        Assert.Contains("Seu dia no Modo GLP-1", texto);
        Assert.Contains("60 de 86 g (faltam 26 g)", texto);
        Assert.Contains("1,5 de 2,5 L", texto);
        Assert.Contains("Refeições registradas:* 3", texto);
        Assert.DoesNotContain("Faltaram", texto);
        Assert.DoesNotContain("kcal", texto);
    }

    [Fact]
    public void FimDoDia_AbaixoDoPiso_SugereRefeicoesPequenasNuncaComerMenos()
    {
        var texto = WhatsAppMealResponseFormatter.FormatarFimDoDiaGlp1(Dia(30, 700, 2));

        Assert.Contains("Hoje você comeu pouco", texto);
        Assert.DoesNotContain("comer menos", texto);
    }

    [Fact]
    public void FimDoDia_MetaDeProteinaBatida_Parabeniza()
    {
        Assert.Contains("bateu a meta de proteína", WhatsAppMealResponseFormatter.FormatarFimDoDiaGlp1(Dia(90, 1500, 4)));
    }

    [Fact]
    public void FimDoDia_SemRefeicoes_PedeParaRegistrar()
    {
        Assert.Contains("nenhuma refeição registrada", WhatsAppMealResponseFormatter.FormatarFimDoDiaGlp1(Dia(0, 0, 0)));
    }
}
