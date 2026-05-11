using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Runtime;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml;
using System;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Hosting
{
    public static class MigrationAppServiceCollectionExtensions
    {
        public static IServiceCollection AddMigrationApp(
            this IServiceCollection services,
            IConfiguration configuration,
            Action<MigrationAppOptions> configure = null)
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));

            var options = new MigrationAppOptions
            {
                Configuration = configuration
            };
            configure?.Invoke(options);

            services.AddLogging();

            if (options.Providers != null)
            {
                foreach (var provider in options.Providers)
                {
                    if (provider != null)
                        services.AddSingleton<IRepositoryProvider>(provider);
                }
            }

            options.ConfigureServices?.Invoke(services);

            if (!services.Any(service => service.ServiceType == typeof(IRepositoryProvider)))
            {
                if (options.Configuration != null)
                    services.AddYamlMigrationProvider(options.Configuration);
                else
                    services.AddYamlMigrationProvider(new YamlRepositoryOptions());
            }

            services.AddSingleton(sp =>
                new MigrationRuntime(
                    sp.GetRequiredService<ILogger<MigrationRuntime>>(),
                    sp.GetServices<IRepositoryProvider>()));
            services.AddSingleton<MigrationApp>();

            return services;
        }
    }
}
