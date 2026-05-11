using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;
using System.Collections.Generic;

namespace Nevnet.Sitecore.Migration.Hosting
{
    public sealed class MigrationAppOptions
    {
        public ILoggerFactory LoggerFactory { get; set; }
        public IConfiguration Configuration { get; set; }
        public IEnumerable<IRepositoryProvider> Providers { get; set; }
        public Action<IServiceCollection> ConfigureServices { get; set; }
    }
}
