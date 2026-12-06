using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using NutricaoFacil.Application.Interfaces;
using NutricaoFacil.Application.Interfaces.AI;
using NutricaoFacil.Application.Interfaces.Persistence;
using NutricaoFacil.Infrastructure.BackgroundServices;
using NutricaoFacil.Infrastructure.Persistence.Mongo;
using NutricaoFacil.Infrastructure.Repositories;
using NutricaoFacil.Infrastructure.Services;

namespace NutricaoFacil.Infrastructure.Extensions
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
        {
            MongoSerializationConfigurator.Configure();
            var mongoSettings = configuration.GetSection(MongoDbSettings.SectionName).Get<MongoDbSettings>() ?? new MongoDbSettings();

            services.AddSingleton(Options.Create(mongoSettings));
            services.AddSingleton(sp =>
            {
                var settings = sp.GetRequiredService<IOptions<MongoDbSettings>>().Value;

                if (string.IsNullOrWhiteSpace(settings.ConnectionString))
                {
                    throw new InvalidOperationException("MongoDbSettings:ConnectionString não foi configurada.");
                }

                return new MongoClient(settings.ConnectionString);
            });

            services.AddSingleton(sp =>
            {
                var settings = sp.GetRequiredService<IOptions<MongoDbSettings>>().Value;

                if (string.IsNullOrWhiteSpace(settings.DatabaseName))
                {
                    throw new InvalidOperationException("MongoDbSettings:DatabaseName não foi configurado.");
                }

                return sp.GetRequiredService<MongoClient>().GetDatabase(settings.DatabaseName);
            });

            services.AddSingleton<MongoDbContext>();

            // Os serviços em segundo plano sobem na ordem de registro: primeiro a verificação do MongoDB, depois o radar de adesão
            services.AddHostedService<MongoIndexInitializerHostedService>();
            services.AddHostedService<PatientAdherenceBackgroundService>();

            services.AddScoped<INutritionRepository, NutritionRepository>();
            services.AddScoped<IGlp1Repository, Glp1Repository>();
            services.AddScoped<INutritionAgentService, NutritionAgentService>();

            services.AddHttpClient<IWhatsAppSenderService, WhatsAppSenderService>();
            services.AddHttpClient<IMetaMediaService, MetaMediaService>();

            return services;
        }
    }
}
