using System;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorChangeTemplateTests
    {
        [Fact]
        public async Task ChangeTemplateAsyncAwaitsAndDefaultsItemMetadata()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().ChangeTemplateAsync(async _ =>
            {
                entered.TrySetResult(true);
                await gate.Task;
                return new ChangeTemplateInstruction();
            });

            var execution = generator.ExecuteAsync();
            await entered.Task;
            Assert.False(execution.IsCompleted);

            gate.SetResult(true);
            var instructions = (await execution).ToList();
            var change = Assert.IsType<ChangeTemplateInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), change.ItemId);
            Assert.Equal(InstructionGeneratorTestData.RootData.TemplateId, change.TemplateId);
        }

        [Fact]
        public async Task ChangeTemplateDefaultsItemAndTemplateFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().ChangeTemplate(_ => new ChangeTemplateInstruction());

            var instructions = (await generator.ExecuteAsync()).ToList();
            var change = Assert.IsType<ChangeTemplateInstruction>(Assert.Single(instructions));

            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), change.ItemId);
            Assert.Equal(InstructionGeneratorTestData.RootData.TemplateId, change.TemplateId);
        }

        [Fact]
        public async Task ChangeTemplateStringOverloadPreservesExplicitItemId()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var itemId = "{cccccccc-cccc-cccc-cccc-cccccccccccc}";
            var templateId = "{dddddddd-dddd-dddd-dddd-dddddddddddd}";

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().ChangeTemplate(templateId, itemId);

            var instructions = (await generator.ExecuteAsync()).ToList();
            var change = Assert.IsType<ChangeTemplateInstruction>(Assert.Single(instructions));

            Assert.Equal(itemId, change.ItemId);
            Assert.Equal(Guid.Parse(templateId), change.TemplateId);
        }
    }
}
