using System;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorTargetTests
    {
        [Fact]
        public async Task TargetItemIsResolvedLazilyAndCached()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.TargetFields);

            var generator = new InstructionGenerator(source, target);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().Then(ctx =>
            {
                var first = ctx.TargetItem;
                var second = ctx.TargetItem;

                Assert.Same(first, second);
                Assert.NotNull(first);
                Assert.Equal(InstructionGeneratorTestData.RootData.Id, first.Id);
                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(1, target.GetByIdCalls);
            Assert.Equal(0, target.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task TargetItemIsNullWithoutTargetRepository()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().Then(ctx =>
            {
                Assert.Null(ctx.TargetItem);
                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(0, source.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task TargetItemIsNullWhenTargetRepositoryDoesNotContainSameId()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(InstructionGeneratorTestData.SecondaryRootData, InstructionGeneratorTestData.SecondaryFields);

            var generator = new InstructionGenerator(source, target);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().Then(ctx =>
            {
                Assert.Null(ctx.TargetItem);
                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(1, target.GetByIdCalls);
        }

        [Fact]
        public async Task TargetItemParentAndChildrenUseTargetRepository()
        {
            var root = InstructionGeneratorTestData.RootData;
            var child = new ItemData(
                System.Guid.Parse("22222222-2222-2222-2222-222222222222"),
                root.Id,
                System.Guid.Parse("44444444-4444-4444-4444-444444444444"),
                "Child",
                "/sitecore/content/Home/Child",
                "/sitecore/content/Home/Child.yml");

            var source = new FakeItemRepository("source")
                .AddItem(root, InstructionGeneratorTestData.SourceFields)
                .AddItem(child, new FieldContainer().SetShared("Title", "Child Title"));
            var target = new FakeItemRepository("target")
                .AddItem(root, InstructionGeneratorTestData.TargetFields)
                .AddItem(child, new FieldContainer().SetShared("Title", "Child Title"));

            var generator = new InstructionGenerator(source, target);
            generator.Path(root.Path).RootAndChildren().Then(ctx =>
            {
                var targetItem = ctx.TargetItem;
                Assert.NotNull(targetItem);

                if (ctx.SourceItem.Id == root.Id)
                {
                    var children = targetItem.Children;

                    Assert.Null(targetItem.Parent);
                    Assert.Single(children);
                    Assert.Equal(child.Id, children[0].Id);
                }
                else
                {
                    var parent = targetItem.Parent;
                    var children = targetItem.Children;

                    Assert.Equal(root.Id, parent.Id);
                    Assert.Empty(children);
                }

                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.True(target.GetByIdCalls >= 1);
            Assert.True(target.GetChildrenCalls >= 2);
        }
    }
}
