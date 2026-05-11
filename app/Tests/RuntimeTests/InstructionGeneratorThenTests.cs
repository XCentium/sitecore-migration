using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorThenTests
    {
        [Fact]
        public async Task ThenAsyncIsAwaitedBeforeExecutionCompletes()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().ThenAsync(async ctx =>
            {
                entered.TrySetResult(true);
                await gate.Task;
                return new DeleteItemInstruction
                {
                    ItemId = ctx.SourceItem.Id.ToString("B").ToUpperInvariant()
                };
            });

            var execution = generator.ExecuteAsync();
            await entered.Task;
            Assert.False(execution.IsCompleted);

            gate.SetResult(true);
            var instructions = (await execution).ToList();
            var delete = Assert.IsType<DeleteItemInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), delete.ItemId);
        }
    }
}
