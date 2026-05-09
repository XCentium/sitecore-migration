using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Runtime;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml;
using System;

namespace Nevnet.Sitecore.Migration.Cli
{
    internal static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddMigrationLogging(this IServiceCollection services)
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));

            services.AddLogging(builder => builder.AddConsole());
            return services;
        }

        public static IServiceCollection AddYamlMigrationProvider(this IServiceCollection services)
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));

            services.AddSingleton<IRepositoryProvider>(sp =>
                new YamlRepositoryProvider(sp.GetRequiredService<ILogger<YamlRepositoryProvider>>()));
            return services;
        }

        public static IServiceCollection AddMigrationRuntime(this IServiceCollection services)
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));

            services.AddSingleton(sp =>
                new MigrationRuntime(
                    sp.GetRequiredService<ILogger<Nevnet.Sitecore.Migration.Runtime.MigrationRuntime>>(),
                    sp.GetServices<IRepositoryProvider>()));

            return services;
        }
    }
}


