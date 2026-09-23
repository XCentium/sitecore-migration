using System;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Caching
{
    internal interface IRepositoryFieldReader
    {
        ValueTask<IItemFields> ReadAsync(
            Guid itemId,
            ProviderItemLocator locator,
            FieldReadOptions options,
            CancellationToken cancellationToken);
    }
}
