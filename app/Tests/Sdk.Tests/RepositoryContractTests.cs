using Xunit;

namespace Nevnet.Sitecore.Migration.Sdk.Tests
{
    public sealed class RepositoryContractTests
    {
        [Fact]
        public void FieldReadOptionsExposeTheThreeCacheBehaviors()
        {
            Assert.Equal(FieldCacheBehavior.Default, FieldReadOptions.Default.CacheBehavior);
            Assert.Equal(FieldCacheBehavior.Bypass, FieldReadOptions.BypassCache.CacheBehavior);
            Assert.Equal(FieldCacheBehavior.Refresh, FieldReadOptions.RefreshCache.CacheBehavior);
        }

        [Fact]
        public void ProviderLocatorsUseOrdinalIdentity()
        {
            Assert.Equal(new ProviderItemLocator("file", "a.yml"), new ProviderItemLocator("file", "a.yml"));
            Assert.NotEqual(new ProviderItemLocator("file", "a.yml"), new ProviderItemLocator("file", "A.yml"));
        }
    }
}
