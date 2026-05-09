using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;

namespace Nevnet.Sitecore.Migration.Yaml
{
    public static class YamlMigrationServiceCollectionExtensions
    {
        private const string ConfigurationSectionName = "Providers:Yaml";

        public static IServiceCollection AddYamlMigrationProvider(this IServiceCollection services, IConfiguration configuration)
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));

            if (configuration == null)
                throw new ArgumentNullException(nameof(configuration));

            services.Configure<YamlRepositoryOptions>(configuration.GetSection(ConfigurationSectionName));
            services.AddSingleton<YamlRepositoryProvider>(sp =>
                new YamlRepositoryProvider(
                    sp.GetRequiredService<ILogger<YamlRepositoryProvider>>(),
                    sp.GetRequiredService<IOptions<YamlRepositoryOptions>>().Value));
            services.AddSingleton<IRepositoryProvider>(sp => sp.GetRequiredService<YamlRepositoryProvider>());
            return services;
        }

        public static IServiceCollection AddYamlMigrationProvider(this IServiceCollection services, YamlRepositoryOptions options)
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));

            services.AddSingleton(Options.Create(options ?? new YamlRepositoryOptions()));
            services.AddSingleton<YamlRepositoryProvider>(sp =>
                new YamlRepositoryProvider(
                    sp.GetRequiredService<ILogger<YamlRepositoryProvider>>(),
                    sp.GetRequiredService<IOptions<YamlRepositoryOptions>>().Value));
            services.AddSingleton<IRepositoryProvider>(sp => sp.GetRequiredService<YamlRepositoryProvider>());
            return services;
        }
    }
}
