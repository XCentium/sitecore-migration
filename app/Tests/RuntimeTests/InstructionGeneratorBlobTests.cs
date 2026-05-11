using System;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorBlobTests
    {
        [Fact]
        public async Task ResolveBlobSentinelsReplacesSharedAndVersionedBlobValues()
        {
            var itemId = Guid.Parse("11111111-1111-1111-1111-111111111111");
            var blobValue = Convert.ToBase64String(new byte[] { 1, 2, 3, 4 });
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields)
                .AddBlobValue(itemId, blobValue)
                .AddBlobValue(itemId, blobValue, "en", "1");

            var context = new TestPathContext();
            context.SourceItem = ResolvedItem.FromSourceData(source, context, source.GetById(itemId));
            var container = new FieldContainer()
                .SetShared("Blob", FieldContainer.BlobSentinel)
                .SetVersioned("en", 1, "Blob", FieldContainer.BlobSentinel);

            var resolved = await container.ResolveBlobSentinelsAsync(context);

            Assert.Equal(FieldContainer.BlobSentinel, container.GetShared("Blob"));
            Assert.StartsWith($"/-/media/{itemId.ToString("N").ToUpperInvariant()}", resolved.GetShared("Blob"), StringComparison.OrdinalIgnoreCase);
            Assert.Contains("?md5=", resolved.GetShared("Blob"));
            Assert.StartsWith($"/-/media/{itemId.ToString("N").ToUpperInvariant()}", resolved.GetVersioned("en", 1, "Blob"), StringComparison.OrdinalIgnoreCase);
            Assert.Contains("?md5=", resolved.GetVersioned("en", 1, "Blob"));
        }

        [Fact]
        public async Task UpdateFieldsResolvesBlobSentinelsIntoInstructionPayload()
        {
            var itemId = Guid.Parse("11111111-1111-1111-1111-111111111111");
            var blobValue = Convert.ToBase64String(new byte[] { 1, 2, 3, 4 });
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields)
                .AddBlobValue(itemId, blobValue)
                .AddBlobValue(itemId, blobValue, "en", "1");

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().UpdateFields(_ =>
                new FieldContainer()
                    .SetShared("Blob", FieldContainer.BlobSentinel)
                    .SetVersioned("en", 1, "Blob", FieldContainer.BlobSentinel));

            var instructions = (await generator.ExecuteAsync()).ToList();
            var update = Assert.IsType<UpdateFieldsInstruction>(Assert.Single(instructions));

            Assert.NotEqual(FieldContainer.BlobSentinel, update.Fields.GetShared("Blob"));
            Assert.StartsWith($"/-/media/{itemId.ToString("N").ToUpperInvariant()}", update.Fields.GetShared("Blob"), StringComparison.OrdinalIgnoreCase);
            Assert.Contains("?md5=", update.Fields.GetShared("Blob"));
            Assert.NotEqual(FieldContainer.BlobSentinel, update.Fields.GetVersioned("en", 1, "Blob"));
            Assert.StartsWith($"/-/media/{itemId.ToString("N").ToUpperInvariant()}", update.Fields.GetVersioned("en", 1, "Blob"), StringComparison.OrdinalIgnoreCase);
            Assert.Contains("?md5=", update.Fields.GetVersioned("en", 1, "Blob"));
            Assert.Equal(2, source.GetBlobValueAsyncCalls);
        }
    }
}
