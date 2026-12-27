namespace NutricaoFacil.Api.Scheduling
{
    // Seção "Agendador" da configuração. Substitui o agendador externo (cron-job.org): a própria API dispara as
    // rotas de mensagens automáticas nos horários abaixo. Vem DESLIGADO; só liga com Agendador__Habilitado=true.
    public class AgendadorOptions
    {
        public const string SectionName = "Agendador";

        // Desligado por padrão: ligar sem desligar o agendador externo não duplica envios (as rotas são idempotentes),
        // mas é melhor desligar um dos dois.
        public bool Habilitado { get; set; }

        // Depois do horário marcado a tarefa ainda pode rodar nesta janela (cobre reinício do serviço no horário).
        // Passou da janela sem rodar, a tarefa fica para o dia seguinte.
        public int ToleranciaMinutos { get; set; } = 30;

        // Se vier vazia, vale TarefasPadrao. Quando informada, SUBSTITUI a lista padrão inteira
        // (Agendador__Tarefas__0__Acao, Agendador__Tarefas__0__Horario, ...).
        public List<TarefaAgendada>? Tarefas { get; set; }

        public IReadOnlyList<TarefaAgendada> TarefasEfetivas => Tarefas is { Count: > 0 } ? Tarefas : TarefasPadrao;

        // Os mesmos horários que estavam no agendador externo (horário de Brasília)
        public static readonly IReadOnlyList<TarefaAgendada> TarefasPadrao = new List<TarefaAgendada>
        {
            new() { Nome = "Lembrete diário (café da manhã)", Acao = AcoesAgendadas.LembreteDiario, Horario = "09:30" },
            new() { Nome = "Lembrete diário (almoço)", Acao = AcoesAgendadas.LembreteDiario, Horario = "12:00" },
            new() { Nome = "Resumo de fim de dia", Acao = AcoesAgendadas.FeedbackFimDoDia, Horario = "20:30" },
            new() { Nome = "Oferta de fim de teste", Acao = AcoesAgendadas.OfertasExpiradas, Horario = "10:00" },
            new() { Nome = "GLP-1: lembrete de aplicação", Acao = AcoesAgendadas.Glp1Lembrete, Horario = "09:00" },
            new() { Nome = "GLP-1: alerta de ingestão baixa", Acao = AcoesAgendadas.Glp1Alerta, Horario = "21:00" }
        };
    }

    public class TarefaAgendada
    {
        public string? Nome { get; set; }

        // Uma das constantes de AcoesAgendadas
        public string? Acao { get; set; }

        // "HH:mm", horário de Brasília (UTC-3 fixo, como no resto do sistema)
        public string? Horario { get; set; }

        public string Rotulo => string.IsNullOrWhiteSpace(Nome) ? $"{Acao} {Horario}" : Nome!;
    }

    public static class AcoesAgendadas
    {
        public const string LembreteDiario = "lembrete-diario";           // POST send-daily-reminders
        public const string LembreteAgua = "lembrete-agua";               // POST send-water-reminders
        public const string FeedbackFimDoDia = "feedback-fim-do-dia";     // POST send-end-of-day-feedback
        public const string LembreteTrial = "lembrete-trial";             // POST send-trial-reminders
        public const string OfertasExpiradas = "ofertas-expiradas";       // POST send-expired-offers
        public const string Glp1Lembrete = "glp1-lembrete";               // POST send-glp1-reminders?tipo=lembrete
        public const string Glp1Alerta = "glp1-alerta";                   // POST send-glp1-reminders?tipo=alerta

        public static readonly IReadOnlyList<string> Todas = new[]
        {
            LembreteDiario, LembreteAgua, FeedbackFimDoDia, LembreteTrial, OfertasExpiradas, Glp1Lembrete, Glp1Alerta
        };
    }
}
