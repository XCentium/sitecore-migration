using Microsoft.Extensions.DependencyInjection;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;

namespace Nevnet.Sitecore.Migration.Cli
{
    internal static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddItemProvider<TProvider>(this IServiceCollection services)
            where TProvider : class, IItemRepositoryProvider
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));

            services.AddSingleton<IItemRepositoryProvider, TProvider>();
            return services;
        }
    }
}
