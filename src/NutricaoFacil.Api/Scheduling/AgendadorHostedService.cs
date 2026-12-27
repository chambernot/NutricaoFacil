using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NutricaoFacil.Api.Controllers;
using NutricaoFacil.Application.Services.Glp1;

namespace NutricaoFacil.Api.Scheduling
{
    // Dispara as rotas de mensagens automáticas nos horários configurados, no lugar do agendador externo.
    // Chama os mesmos métodos do WhatsAppController que as rotas /api/whatsapp/send-*, então valem as mesmas
    // regras, o mesmo público e os mesmos controles de repetição (CronExecutionLogs, ExpiredOfferSent etc.).
    //
    // Atenção no Render: serviço gratuito "dorme" sem tráfego, e dormindo nada dispara. Para este agendador
    // valer, o serviço precisa ficar sempre ligado (plano pago).
    public class AgendadorHostedService : BackgroundService
    {
        private static readonly TimeSpan IntervaloVerificacao = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan EsperaInicial = TimeSpan.FromSeconds(20);

        private readonly IServiceProvider _serviceProvider;
        private readonly AgendadorOptions _options;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AgendadorHostedService> _logger;

        // Tarefa (horário + ação) → último dia de Brasília em que rodou. Reinício do serviço zera isto,
        // e é seguro: dentro da tolerância as rotas se protegem contra repetição.
        private readonly Dictionary<string, string> _ultimoDiaExecutado = new();

        public AgendadorHostedService(
            IServiceProvider serviceProvider,
            IOptions<AgendadorOptions> options,
            IConfiguration configuration,
            ILogger<AgendadorHostedService> logger)
        {
            _serviceProvider = serviceProvider;
            _options = options.Value;
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.Habilitado)
            {
                _logger.LogInformation("[Agendador] Desligado (Agendador:Habilitado = false). Os envios dependem do agendador externo.");
                return;
            }

            if (string.IsNullOrWhiteSpace(_configuration["CronSecret"]))
            {
                _logger.LogError("[Agendador] Ligado, mas CronSecret não está configurado: as rotas recusariam todos os disparos. Agendador não iniciado.");
                return;
            }

            var tarefas = ValidarTarefas(_options.TarefasEfetivas);
            _logger.LogInformation("[Agendador] Ligado com {Quantidade} tarefa(s): {Tarefas}",
                tarefas.Count, string.Join("; ", tarefas.Select(t => $"{t.Horario} {t.Acao}")));

            try
            {
                await Task.Delay(EsperaInicial, stoppingToken);

                using var timer = new PeriodicTimer(IntervaloVerificacao);
                do
                {
                    await VerificarAsync(tarefas, DateTime.UtcNow, stoppingToken);
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException)
            {
                // Serviço encerrando
            }
        }

        // Tarefa com ação desconhecida ou horário inválido é ignorada, com aviso
        internal List<TarefaAgendada> ValidarTarefas(IEnumerable<TarefaAgendada> tarefas)
        {
            var validas = new List<TarefaAgendada>();
            foreach (var t in tarefas)
            {
                if (t.Acao == null || !AcoesAgendadas.Todas.Contains(t.Acao))
                {
                    _logger.LogWarning("[Agendador] Tarefa ignorada: ação desconhecida '{Acao}'. Ações aceitas: {Aceitas}.",
                        t.Acao, string.Join(", ", AcoesAgendadas.Todas));
                    continue;
                }

                if (AgendadorCalculo.LerHorario(t.Horario) == null)
                {
                    _logger.LogWarning("[Agendador] Tarefa '{Tarefa}' ignorada: horário inválido '{Horario}' (use HH:mm).", t.Rotulo, t.Horario);
                    continue;
                }

                validas.Add(t);
            }
            return validas;
        }

        internal async Task VerificarAsync(IReadOnlyList<TarefaAgendada> tarefas, DateTime agoraUtc, CancellationToken ct)
        {
            foreach (var tarefa in tarefas)
            {
                var chave = $"{tarefa.Acao}@{tarefa.Horario}";
                _ultimoDiaExecutado.TryGetValue(chave, out var ultimoDia);

                if (!AgendadorCalculo.DevidaAgora(tarefa.Horario, agoraUtc, ultimoDia, _options.ToleranciaMinutos)) continue;

                // Marca antes de rodar: uma tarefa lenta ou com erro não é repetida a cada 30 s
                _ultimoDiaExecutado[chave] = AgendadorCalculo.DiaBrasilia(agoraUtc);

                await ExecutarAsync(tarefa, ct);
            }
        }

        private async Task ExecutarAsync(TarefaAgendada tarefa, CancellationToken ct)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var servicos = scope.ServiceProvider;
                var controller = ActivatorUtilities.CreateInstance<WhatsAppController>(servicos);
                var segredo = _configuration["CronSecret"] ?? string.Empty;

                IActionResult resultado = tarefa.Acao switch
                {
                    AcoesAgendadas.LembreteDiario => await controller.SendDailyReminders(segredo),
                    AcoesAgendadas.LembreteAgua => await controller.SendWaterReminders(segredo),
                    AcoesAgendadas.FeedbackFimDoDia => await controller.SendEndOfDayFeedback(segredo),
                    AcoesAgendadas.LembreteTrial => await controller.SendTrialReminders(segredo),
                    AcoesAgendadas.OfertasExpiradas => await controller.SendExpiredOffers(segredo),
                    AcoesAgendadas.Glp1Lembrete => await controller.SendGlp1Reminders(
                        segredo, servicos.GetRequiredService<Glp1ReminderService>(), tipo: "lembrete"),
                    AcoesAgendadas.Glp1Alerta => await controller.SendGlp1Reminders(
                        segredo, servicos.GetRequiredService<Glp1ReminderService>(), tipo: "alerta"),
                    _ => throw new InvalidOperationException($"Ação desconhecida: {tarefa.Acao}")
                };

                var status = (resultado as ObjectResult)?.StatusCode ?? (resultado as StatusCodeResult)?.StatusCode ?? 200;
                var detalhe = (resultado as ObjectResult)?.Value;

                if (status >= 400)
                {
                    _logger.LogWarning("[Agendador] '{Tarefa}' respondeu {Status}: {Detalhe}", tarefa.Rotulo, status, detalhe);
                }
                else
                {
                    _logger.LogInformation("[Agendador] '{Tarefa}' concluída ({Status}): {Detalhe}", tarefa.Rotulo, status, detalhe);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Agendador] Falha ao executar '{Tarefa}'.", tarefa.Rotulo);
            }
        }
    }
}
