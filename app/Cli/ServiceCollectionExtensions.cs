using Microsoft.Extensions.DependencyInjection;
using Nevnet.Sitecore.Migration.Source;
using System;

namespace Nevnet.Sitecore.Migration.Cli
{
    internal static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddSourceProvider<TProvider>(this IServiceCollection services)
            where TProvider : class, ISourceRepositoryProvider
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));

            services.AddSingleton<ISourceRepositoryProvider, TProvider>();
            return services;
        }
    }
}
