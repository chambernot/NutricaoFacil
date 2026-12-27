using MongoDB.Bson;
using MongoDB.Driver;

namespace NutricaoFacil.Api.Controllers
{
    // Quem NÃO recebe as mensagens automáticas por template (lembretes, resumo de fim de dia, água, campanha do teste,
    // oferta de fim de teste): pacientes acompanhados por nutricionista e parceiros. Só recebe quem usa o Nutrição Fácil
    // por conta própria (B2C). As definições são as mesmas que o webhook usa para classificar o usuário.
    public static class PublicoMensagensAutomaticas
    {
        // ProfessionalId gravado no cadastro do usuário que usa por conta própria
        public const string ProfissionalB2c = "b2c_autonomous_user";

        // Paciente cadastrado por uma nutricionista (ProfessionalId diferente do usuário autônomo)
        public static bool GerenciadoPorNutricionista(BsonDocument? paciente) =>
            paciente != null &&
            paciente.TryGetValue("ProfessionalId", out var profissional) &&
            profissional.IsString &&
            profissional.AsString != ProfissionalB2c;

        // Liberado pelo dono no painel (Partner = true)
        public static bool Parceiro(BsonDocument? trial) =>
            trial != null &&
            trial.TryGetValue("Partner", out var parceiro) &&
            parceiro.IsBoolean &&
            parceiro.AsBoolean;

        // Telefones (_id) de todos os pacientes de nutricionista e de todos os parceiros
        public static async Task<HashSet<string>> ObterExcluidosAsync(IMongoDatabase database)
        {
            var excluidos = new HashSet<string>();

            var pacientes = await database.GetCollection<BsonDocument>("Nutrition_Patients")
                .Find(Builders<BsonDocument>.Filter.And(
                    Builders<BsonDocument>.Filter.Exists("ProfessionalId"),
                    Builders<BsonDocument>.Filter.Ne("ProfessionalId", ProfissionalB2c)))
                .Project(Builders<BsonDocument>.Projection.Include("ProfessionalId"))
                .ToListAsync();

            foreach (var paciente in pacientes)
            {
                if (GerenciadoPorNutricionista(paciente) && paciente["_id"].IsString)
                {
                    excluidos.Add(paciente["_id"].AsString);
                }
            }

            var parceiros = await database.GetCollection<BsonDocument>("B2C_Trial_Users")
                .Find(Builders<BsonDocument>.Filter.Eq("Partner", true))
                .Project(Builders<BsonDocument>.Projection.Include("Partner"))
                .ToListAsync();

            foreach (var parceiro in parceiros)
            {
                if (Parceiro(parceiro) && parceiro["_id"].IsString)
                {
                    excluidos.Add(parceiro["_id"].AsString);
                }
            }

            return excluidos;
        }
    }
}
