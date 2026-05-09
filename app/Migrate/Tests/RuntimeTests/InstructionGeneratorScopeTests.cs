using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorScopeTests
    {
        [Fact]
        public async Task ChildrenOnlyScopeProcessesImmediateChildrenOnly()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields)
                .AddItem(new ItemData(
                    Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    InstructionGeneratorTestData.RootData.Id,
                    Guid.Parse("44444444-4444-4444-4444-444444444444"),
                    "Child",
                    "/sitecore/content/Home/Child",
                    "/sitecore/content/Home/Child.yml"),
                    new FieldContainer().SetShared("Title", "Child Title"));

            var seen = new List<Guid>();
            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).ChildrenOnly().Then(ctx =>
            {
                seen.Add(ctx.SourceItem.Id);
                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Single(seen);
            Assert.Contains(Guid.Parse("22222222-2222-2222-2222-222222222222"), seen);
        }

        [Fact]
        public async Task DescendantsOnlyScopeProcessesAllDescendantsWithoutRoot()
        {
            var root = InstructionGeneratorTestData.RootData;
            var child = new ItemData(
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                root.Id,
                Guid.Parse("44444444-4444-4444-4444-444444444444"),
                "Child",
                "/sitecore/content/Home/Child",
                "/sitecore/content/Home/Child.yml");
            var grandchild = new ItemData(
                Guid.Parse("33333333-3333-3333-3333-333333333333"),
                child.Id,
                Guid.Parse("44444444-4444-4444-4444-444444444444"),
                "Grandchild",
                "/sitecore/content/Home/Child/Grandchild",
                "/sitecore/content/Home/Child/Grandchild.yml");

            var source = new FakeItemRepository("source")
                .AddItem(root, InstructionGeneratorTestData.SourceFields)
                .AddItem(child, new FieldContainer().SetShared("Title", "Child Title"))
                .AddItem(grandchild, new FieldContainer().SetShared("Title", "Grandchild Title"));

            var seen = new List<Guid>();
            var generator = new InstructionGenerator(source);
            generator.Path(root.Path).DescendantsOnly().Then(ctx =>
            {
                seen.Add(ctx.SourceItem.Id);
                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(2, seen.Count);
            Assert.DoesNotContain(root.Id, seen);
            Assert.Contains(child.Id, seen);
            Assert.Contains(grandchild.Id, seen);
        }

        [Fact]
        public async Task RootAndDescendantsScopeIncludesRootAndAllDescendants()
        {
            var root = InstructionGeneratorTestData.RootData;
            var child = new ItemData(
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                root.Id,
                Guid.Parse("44444444-4444-4444-4444-444444444444"),
                "Child",
                "/sitecore/content/Home/Child",
                "/sitecore/content/Home/Child.yml");

            var source = new FakeItemRepository("source")
                .AddItem(root, InstructionGeneratorTestData.SourceFields)
                .AddItem(child, new FieldContainer().SetShared("Title", "Child Title"));

            var seen = new List<Guid>();
            var generator = new InstructionGenerator(source);
            generator.Path(root.Path).RootAndDescendants().Then(ctx =>
            {
                seen.Add(ctx.SourceItem.Id);
                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(2, seen.Count);
            Assert.Contains(root.Id, seen);
            Assert.Contains(child.Id, seen);
        }

        [Fact]
        public async Task AsParallelProcessesAllRoots()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields)
                .AddItem(InstructionGeneratorTestData.SecondaryRootData, InstructionGeneratorTestData.SecondaryFields);

            var seen = new List<Guid>();
            var generator = new InstructionGenerator(source);
            var stage = generator.Path(InstructionGeneratorTestData.RootData.Path, InstructionGeneratorTestData.SecondaryRootData.Path).RootOnly();
            stage.AsParallel(2);
            stage.Then(ctx =>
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

        [Fact]
        public async Task ParentAndChildrenUseRepositoryMetadataWithoutLoadingFields()
        {
            var root = InstructionGeneratorTestData.RootData;
            var child = new ItemData(
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                root.Id,
                Guid.Parse("44444444-4444-4444-4444-444444444444"),
                "Child",
                "/sitecore/content/Home/Child",
                "/sitecore/content/Home/Child.yml");

            var source = new FakeItemRepository("source")
                .AddItem(root, InstructionGeneratorTestData.SourceFields)
                .AddItem(child, new FieldContainer().SetShared("Title", "Child Title"));

            var seen = new List<Guid>();

            var generator = new InstructionGenerator(source);
            generator.Path(root.Path).RootAndChildren().Then(ctx =>
            {
                seen.Add(ctx.SourceItem.Id);

                if (ctx.SourceItem.Id == root.Id)
                {
                    var children = ctx.SourceItem.Children;
                    Assert.Null(ctx.SourceItem.Parent);
                    Assert.Single(children);
                    Assert.Equal(child.Id, children[0].Id);
                }
                else
                {
                    var parent = ctx.SourceItem.Parent;
                    var children = ctx.SourceItem.Children;

                    Assert.Equal(root.Id, parent.Id);
                    Assert.Empty(children);
                }

                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Contains(root.Id, seen);
            Assert.Contains(child.Id, seen);
            Assert.Equal(0, source.GetFieldsAsyncCalls);
            Assert.Equal(1, source.GetByIdCalls);
            Assert.Equal(2, source.GetChildrenCalls);
        }
    }
}
