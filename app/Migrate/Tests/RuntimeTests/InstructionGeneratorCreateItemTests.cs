using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorCreateItemTests
    {
        [Fact]
        public async Task CreateItemAsyncAwaitsAndDefaultsItemMetadata()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().CreateItemAsync(async _ =>
            {
                entered.TrySetResult(true);
                await gate.Task;
                return new CreateItemInstruction();
            });

            var execution = generator.ExecuteAsync();
            await entered.Task;
            Assert.False(execution.IsCompleted);

            gate.SetResult(true);
            var instructions = (await execution).ToList();
            var create = Assert.IsType<CreateItemInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), create.ItemId);
            Assert.Equal(InstructionGeneratorTestData.RootData.Name, create.Name);
            Assert.Equal(InstructionGeneratorTestData.RootData.ParentId.ToString("B").ToUpperInvariant(), create.Parent);
            Assert.Equal(InstructionGeneratorTestData.RootData.TemplateId, create.TemplateId);
        }

        [Fact]
        public async Task CreateItemDefaultsItemMetadataFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().CreateItem(_ => new CreateItemInstruction());

            var instructions = (await generator.ExecuteAsync()).ToList();
            var create = Assert.IsType<CreateItemInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), create.ItemId);
            Assert.Equal(InstructionGeneratorTestData.RootData.Name, create.Name);
            Assert.Equal(InstructionGeneratorTestData.RootData.ParentId.ToString("B").ToUpperInvariant(), create.Parent);
            Assert.Equal(InstructionGeneratorTestData.RootData.TemplateId, create.TemplateId);
        }
    }
}
