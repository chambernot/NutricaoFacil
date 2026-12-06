namespace NutricaoFacil.Infrastructure.Persistence.Mongo;

// Coleções do Modo GLP-1. As demais coleções da Nutrição Fácil (Nutrition_MealLogs, DailyGoals, WaterLogs,
// B2C_Trial_Users etc.) são acessadas pelo nome direto nos repositórios e controllers, como sempre foi.
public static class MongoCollectionNames
{
    public const string Glp1Profiles = "Glp1Profiles";
    public const string Glp1SymptomLogs = "Glp1SymptomLogs";
    public const string Glp1Alerts = "Glp1Alerts";
    public const string Glp1ReminderLogs = "Glp1ReminderLogs";
}
