using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorDeleteAndResetTests
    {
        [Fact]
        public async Task DeleteItemAsyncAwaitsAndDefaultsItemId()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().DeleteItemAsync(async _ =>
            {
                entered.TrySetResult(true);
                await gate.Task;
                return new DeleteItemInstruction();
            });

            var execution = generator.ExecuteAsync();
            await entered.Task;
            Assert.False(execution.IsCompleted);

            gate.SetResult(true);
            var instructions = (await execution).ToList();
            var delete = Assert.IsType<DeleteItemInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), delete.ItemId);
        }

        [Fact]
        public async Task DeleteItemDefaultsItemIdFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().DeleteItem(_ => new DeleteItemInstruction());

            var instructions = (await generator.ExecuteAsync()).ToList();
            var delete = Assert.IsType<DeleteItemInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), delete.ItemId);
        }

        [Fact]
        public async Task DeleteItemWithoutArgumentsUsesCurrentSourceItemId()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().DeleteItem();

            var instructions = (await generator.ExecuteAsync()).ToList();
            var delete = Assert.IsType<DeleteItemInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), delete.ItemId);
        }

        [Fact]
        public async Task ResetVersionsAsyncAwaitsAndDefaultsItemId()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().ResetVersionsAsync(async _ =>
            {
                entered.TrySetResult(true);
                await gate.Task;
                return new ResetVersionsInstruction();
            });

            var execution = generator.ExecuteAsync();
            await entered.Task;
            Assert.False(execution.IsCompleted);

            gate.SetResult(true);
            var instructions = (await execution).ToList();
            var reset = Assert.IsType<ResetVersionsInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), reset.ItemId);
        }

        [Fact]
        public async Task ResetVersionsDefaultsItemIdFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().ResetVersions(_ => new ResetVersionsInstruction());

            var instructions = (await generator.ExecuteAsync()).ToList();
            var reset = Assert.IsType<ResetVersionsInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), reset.ItemId);
        }
    }
}
