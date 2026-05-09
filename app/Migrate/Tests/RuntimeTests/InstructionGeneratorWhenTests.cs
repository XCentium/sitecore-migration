using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorWhenTests
    {
        [Fact]
        public async Task WhenCanBlockRuleExecution()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var executed = false;
            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly()
                .When(_ => false)
                .Then(_ =>
                {
                    executed = true;
                    return Enumerable.Empty<IInstruction>();
                });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.False(executed);
            Assert.Equal(0, source.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task WhenWithSourceFieldsPreloadsSourceFields()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly()
                .When((ctx, sourceFields) =>
                {
                    Assert.NotNull(ctx.SourceItem);
                    Assert.Equal("Source Title", sourceFields["Title"]);
                    return true;
                })
                .Then(_ => Enumerable.Empty<IInstruction>());

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(1, source.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task WhenWithSourceAndTargetFieldsPreloadsTargetFields()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.TargetFields);

            var generator = new InstructionGenerator(source, target);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly()
                .When((ctx, sourceFields, targetFields) =>
                {
                    Assert.NotNull(ctx.TargetItem);
                    Assert.Equal("Source Title", sourceFields["Title"]);
                    Assert.Equal("Target Title", targetFields["Title"]);
                    return true;
                })
                .Then(_ => Enumerable.Empty<IInstruction>());

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(1, source.GetFieldsAsyncCalls);
            Assert.Equal(1, target.GetByIdCalls);
            Assert.Equal(1, target.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task WhenAsyncCanBlockRuleExecution()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var executed = false;
            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly()
                .WhenAsync(_ => Task.FromResult(false))
                .Then(_ =>
                {
                    executed = true;
                    return Enumerable.Empty<IInstruction>();
                });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.False(executed);
            Assert.Equal(0, source.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task WhenAsyncWithSourceFieldsPreloadsSourceFields()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly()
                .WhenAsync(async (ctx, sourceFields) =>
                {
                    await Task.Yield();
                    Assert.NotNull(ctx.SourceItem);
                    Assert.Equal("Source Title", sourceFields["Title"]);
                    return true;
                })
                .Then(_ => Enumerable.Empty<IInstruction>());

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(1, source.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task WhenAsyncWithSourceAndTargetFieldsPreloadsTargetFields()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.TargetFields);

            var generator = new InstructionGenerator(source, target);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly()
                .WhenAsync(async (ctx, sourceFields, targetFields) =>
                {
                    await Task.Yield();
                    Assert.NotNull(ctx.TargetItem);
                    Assert.Equal("Source Title", sourceFields["Title"]);
                    Assert.Equal("Target Title", targetFields["Title"]);
                    return true;
                })
                .Then(_ => Enumerable.Empty<IInstruction>());

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(1, source.GetFieldsAsyncCalls);
            Assert.Equal(1, target.GetByIdCalls);
            Assert.Equal(1, target.GetFieldsAsyncCalls);
        }
    }
}
