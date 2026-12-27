using System.Globalization;

namespace NutricaoFacil.Api.Scheduling
{
    // Regra de "está na hora?" do agendador interno, sem relógio nem banco (testável).
    public static class AgendadorCalculo
    {
        // Brasília: UTC-3 fixo, como no resto do sistema
        public static DateTime ParaBrasilia(DateTime agoraUtc) => agoraUtc.AddHours(-3);

        // "09:30" → 09:30; nulo se o texto não for um horário válido
        public static TimeSpan? LerHorario(string? horario)
        {
            if (string.IsNullOrWhiteSpace(horario)) return null;
            return TimeSpan.TryParseExact(horario.Trim(), @"h\:mm", CultureInfo.InvariantCulture, out var t) &&
                   t >= TimeSpan.Zero && t < TimeSpan.FromDays(1)
                ? t
                : null;
        }

        // Dia de Brasília no formato usado para lembrar o que já rodou ("2026-12-27")
        public static string DiaBrasilia(DateTime agoraUtc) => ParaBrasilia(agoraUtc).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // Verdadeiro quando a tarefa já passou do horário de hoje, ainda está dentro da tolerância
        // e ainda não rodou hoje.
        public static bool DevidaAgora(string? horario, DateTime agoraUtc, string? ultimoDiaExecutado, int toleranciaMinutos)
        {
            var hora = LerHorario(horario);
            if (hora == null) return false;

            var agoraBr = ParaBrasilia(agoraUtc);
            if (ultimoDiaExecutado == DiaBrasilia(agoraUtc)) return false;

            var marcado = agoraBr.Date + hora.Value;
            var limite = marcado.AddMinutes(Math.Max(1, toleranciaMinutos));
            return agoraBr >= marcado && agoraBr < limite;
        }
    }
}
