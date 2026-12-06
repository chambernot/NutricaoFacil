using Microsoft.Extensions.Options;
using MongoDB.Driver;
using NutricaoFacil.Domain.Entities.Glp1;

namespace NutricaoFacil.Infrastructure.Persistence.Mongo;

public sealed class MongoDbContext
{
    public MongoDbContext(IMongoDatabase database, IOptions<MongoDbSettings> settings)
    {
        Database = database ?? throw new ArgumentNullException(nameof(database));
        Settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
    }

    public MongoDbSettings Settings { get; }
    public IMongoDatabase Database { get; }

    public IMongoCollection<Glp1SymptomLog> Glp1SymptomLogs => Database.GetCollection<Glp1SymptomLog>(MongoCollectionNames.Glp1SymptomLogs);
    public IMongoCollection<Glp1Alert> Glp1Alerts => Database.GetCollection<Glp1Alert>(MongoCollectionNames.Glp1Alerts);
}
