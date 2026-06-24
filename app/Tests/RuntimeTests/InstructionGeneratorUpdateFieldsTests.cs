using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorUpdateFieldsTests
    {
        [Fact]
        public async Task SparseUpdateFieldsDoesNotLoadSourceOrTargetFields()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.TargetFields);

            var generator = new InstructionGenerator(source, target);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().UpdateFields(_ => new FieldContainer().SetShared("Title", "Updated"));

            var instructions = (await generator.ExecuteAsync()).ToList();
            var update = Assert.IsType<UpdateFieldsInstruction>(Assert.Single(instructions));

            Assert.Equal("Updated", update.Fields.GetShared("Title"));
            Assert.Equal(0, source.GetFieldsAsyncCalls);
            Assert.Equal(0, target.GetFieldsAsyncCalls);
            Assert.Equal(0, target.GetByIdCalls);
        }

        [Fact]
        public async Task SourceFieldAwareUpdateLoadsSourceFields()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().UpdateFields((ctx, sourceFields) =>
            {
                Assert.NotNull(ctx.SourceItem);
                Assert.Equal("Source Title", sourceFields.GetValue("Title"));
                return new FieldContainer().SetShared("Copy", sourceFields["Title"]);
            });

            var instructions = (await generator.ExecuteAsync()).ToList();
            var update = Assert.IsType<UpdateFieldsInstruction>(Assert.Single(instructions));

            Assert.Equal("Source Title", update.Fields.GetShared("Copy"));
            Assert.Equal(1, source.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task NullFieldContainerDoesNotCreateUpdateFieldsInstruction()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().UpdateFields((ctx, sourceFields) =>
            {
                Assert.NotNull(ctx.SourceItem);
                Assert.NotNull(sourceFields);
                return null;
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(1, source.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task SourceAndTargetFieldAwareUpdateLoadsTargetFieldsWhenTargetExists()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.TargetFields);

            var generator = new InstructionGenerator(source, target);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().UpdateFields((ctx, sourceFields, targetFields) =>
            {
                Assert.NotNull(ctx.TargetItem);
                Assert.Equal("Source Title", sourceFields["Title"]);
                Assert.NotNull(targetFields);
                Assert.Equal("Target Title", targetFields["Title"]);
                return new FieldContainer().SetShared("Combined", $"{sourceFields["Title"]} / {targetFields["Title"]}");
            });

            var instructions = (await generator.ExecuteAsync()).ToList();
            var update = Assert.IsType<UpdateFieldsInstruction>(Assert.Single(instructions));

            Assert.Equal("Source Title / Target Title", update.Fields.GetShared("Combined"));
            Assert.Equal(1, source.GetFieldsAsyncCalls);
            Assert.Equal(1, target.GetByIdCalls);
            Assert.Equal(1, target.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task SourceAndTargetFieldAwareUpdatePassesNullTargetFieldsWhenTargetMissing()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);
            var target = new FakeItemRepository("target");

            var generator = new InstructionGenerator(source, target);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().UpdateFields((ctx, sourceFields, targetFields) =>
            {
                Assert.Null(ctx.TargetItem);
                Assert.NotNull(sourceFields);
                Assert.Null(targetFields);
                return new FieldContainer().SetShared("Title", sourceFields["Title"]);
            });

            var instructions = (await generator.ExecuteAsync()).ToList();
            var update = Assert.IsType<UpdateFieldsInstruction>(Assert.Single(instructions));

            Assert.Equal("Source Title", update.Fields.GetShared("Title"));
            Assert.Equal(1, source.GetFieldsAsyncCalls);
            Assert.Equal(1, target.GetByIdCalls);
            Assert.Equal(0, target.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task UpdateFieldsAsyncAwaitsAndDefaultsItemId()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().UpdateFieldsAsync(async _ =>
            {
                entered.TrySetResult(true);
                await gate.Task;
                return new UpdateFieldsInstruction
                {
                    Fields = new FieldContainer().SetShared("Title", "Updated")
                };
            });

            var execution = generator.ExecuteAsync();
            await entered.Task;
            Assert.False(execution.IsCompleted);

            gate.SetResult(true);
            var instructions = (await execution).ToList();
            var update = Assert.IsType<UpdateFieldsInstruction>(Assert.Single(instructions));

            Assert.Equal("Updated", update.Fields.GetShared("Title"));
            Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), update.ItemId);
            Assert.Equal(0, source.GetFieldsAsyncCalls);
        }
    }
}
