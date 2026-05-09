using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorRenameItemTests
    {
        [Fact]
        public async Task RenameItemAsyncAwaitsAndDefaultsItemId()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().RenameItemAsync(async _ =>
            {
                entered.TrySetResult(true);
                await gate.Task;
                return new RenameItemInstruction { Name = "Renamed" };
            });

            var execution = generator.ExecuteAsync();
            await entered.Task;
            Assert.False(execution.IsCompleted);

            gate.SetResult(true);
            var instructions = (await execution).ToList();
            var rename = Assert.IsType<RenameItemInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), rename.ItemId);
            Assert.Equal("Renamed", rename.Name);
        }

        [Fact]
        public async Task RenameItemDefaultsItemIdFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().RenameItem(_ => new RenameItemInstruction { Name = "Renamed" });

            var instructions = (await generator.ExecuteAsync()).ToList();
            var rename = Assert.IsType<RenameItemInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), rename.ItemId);
            Assert.Equal("Renamed", rename.Name);
        }
    }
}
