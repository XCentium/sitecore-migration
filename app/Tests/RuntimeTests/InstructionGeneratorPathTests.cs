using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorPathTests
    {
        [Fact]
        public async Task PathRootItemOverloadUsesSuppliedRootItem()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var context = new TestPathContext();
            var suppliedRoot = ResolvedItem.FromSourceData(source, context, source.GetById(InstructionGeneratorTestData.RootData.Id));

            var generator = new InstructionGenerator(source);
            generator.Path(suppliedRoot).RootOnly().Then(ctx =>
            {
                Assert.NotNull(ctx.RootItem);
                Assert.Equal(InstructionGeneratorTestData.RootData.Id, ctx.RootItem.Id);
                Assert.Equal(InstructionGeneratorTestData.RootData.Path, ctx.RootItem.Path);
                Assert.Equal(InstructionGeneratorTestData.RootData.Id, ctx.SourceItem.Id);
                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(1, source.GetByIdCalls);
            Assert.Equal(1, source.GetByIdAsyncCalls);
        }

        [Fact]
        public async Task PathMultipleRootsOverloadProcessesEachPath()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields)
                .AddItem(InstructionGeneratorTestData.SecondaryRootData, InstructionGeneratorTestData.SecondaryFields);

            var seen = new List<System.Guid>();
            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path, InstructionGeneratorTestData.SecondaryRootData.Path).RootOnly().Then(ctx =>
            {
                seen.Add(ctx.SourceItem.Id);
                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(2, seen.Count);
            Assert.Contains(InstructionGeneratorTestData.RootData.Id, seen);
            Assert.Contains(InstructionGeneratorTestData.SecondaryRootData.Id, seen);
        }
    }
}
