using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using NutricaoFacil.Domain.Entities.Glp1;

namespace NutricaoFacil.Infrastructure.Persistence.Mongo;

// Confirma a conexão com o MongoDB na subida e garante os índices das coleções do Modo GLP-1.
// Se o MongoDB estiver inacessível, a subida falha (comportamento mantido do LabelWise).
public sealed class MongoIndexInitializerHostedService : IHostedService
{
    private readonly MongoDbContext _context;
    private readonly ILogger<MongoIndexInitializerHostedService> _logger;

    public MongoIndexInitializerHostedService(MongoDbContext context, ILogger<MongoIndexInitializerHostedService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _context.Database.RunCommandAsync((Command<BsonDocument>)"{ ping: 1 }", cancellationToken: cancellationToken);

            // Glp1Profiles usa o telefone como _id e não precisa de índice extra
            await _context.Glp1SymptomLogs.Indexes.CreateManyAsync(
            [
                new CreateIndexModel<Glp1SymptomLog>(Builders<Glp1SymptomLog>.IndexKeys.Ascending(x => x.UserId).Descending(x => x.LoggedAt), new CreateIndexOptions { Name = "ix_glp1_symptom_logs_user_logged_at" })
            ], cancellationToken);

            await _context.Glp1Alerts.Indexes.CreateManyAsync(
            [
                new CreateIndexModel<Glp1Alert>(Builders<Glp1Alert>.IndexKeys.Ascending(x => x.UserId).Descending(x => x.CreatedAt), new CreateIndexOptions { Name = "ix_glp1_alerts_user_created_at" })
            ], cancellationToken);

            _logger.LogInformation("MongoDB conectado e índices garantidos para o banco {DatabaseName}.", _context.Settings.DatabaseName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao inicializar conexão/índices do MongoDB.");
            throw;
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
