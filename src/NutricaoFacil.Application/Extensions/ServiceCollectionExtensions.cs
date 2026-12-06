using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NutricaoFacil.Application.Interfaces;
using NutricaoFacil.Application.Services.Glp1;
using NutricaoFacil.Application.Services.Nutrition;
using NutricaoFacil.Shared.Options;

namespace NutricaoFacil.Application
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddScoped<INutritionService, NutritionService>();

            // Modo GLP-1 (em teste): só age para os telefones de Glp1:AllowedPhones
            services.Configure<Glp1Options>(configuration.GetSection(Glp1Options.SectionName));
            services.AddSingleton(sp => new Glp1GoalCalculator(sp.GetRequiredService<IOptions<Glp1Options>>().Value));
            services.AddScoped<Glp1WhatsAppHandler>();
            services.AddScoped<Glp1ReminderService>();

            return services;
        }
    }
}
