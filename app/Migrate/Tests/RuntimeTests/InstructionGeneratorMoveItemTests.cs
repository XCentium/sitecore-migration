using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorMoveItemTests
    {
        [Fact]
        public async Task MoveItemAsyncAwaitsAndDefaultsItemId()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().MoveItemAsync(async _ =>
            {
                entered.TrySetResult(true);
                await gate.Task;
                return new MoveItemInstruction { Parent = "{22222222-2222-2222-2222-222222222222}" };
            });

            var execution = generator.ExecuteAsync();
            await entered.Task;
            Assert.False(execution.IsCompleted);

            gate.SetResult(true);
            var instructions = (await execution).ToList();
            var move = Assert.IsType<MoveItemInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), move.ItemId);
            Assert.Equal("{22222222-2222-2222-2222-222222222222}", move.Parent);
        }

        [Fact]
        public async Task MoveItemDefaultsItemIdFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().MoveItem(_ => new MoveItemInstruction { Parent = "{22222222-2222-2222-2222-222222222222}" });

            var instructions = (await generator.ExecuteAsync()).ToList();
            var move = Assert.IsType<MoveItemInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), move.ItemId);
            Assert.Equal("{22222222-2222-2222-2222-222222222222}", move.Parent);
        }

        [Fact]
        public async Task MoveItemStringOverloadPreservesExplicitItemAndParentValues()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var itemId = "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}";
            var parentId = "{bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb}";

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().MoveItem(parentId, itemId);

            var instructions = (await generator.ExecuteAsync()).ToList();
            var move = Assert.IsType<MoveItemInstruction>(Assert.Single(instructions));

            Assert.Equal(itemId, move.ItemId);
            Assert.Equal(parentId, move.Parent);
        }
    }
}
