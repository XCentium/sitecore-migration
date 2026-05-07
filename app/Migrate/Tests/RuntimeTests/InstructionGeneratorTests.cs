using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorTests
    {
        [Fact]
        public async Task SparseUpdateFieldsDoesNotLoadSourceOrTargetFields()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(RootData, TargetFields);

            var generator = new InstructionGenerator(source, target);
            generator.Path(RootData.Path).RootOnly().UpdateFields(_ => new FieldContainer().SetShared("Title", "Updated"));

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
                .AddItem(RootData, SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly().UpdateFields((ctx, sourceFields) =>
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
        public async Task SourceAndTargetFieldAwareUpdateLoadsTargetFieldsWhenTargetExists()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(RootData, TargetFields);

            var generator = new InstructionGenerator(source, target);
            generator.Path(RootData.Path).RootOnly().UpdateFields((ctx, sourceFields, targetFields) =>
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
                .AddItem(RootData, SourceFields);
            var target = new FakeItemRepository("target");

            var generator = new InstructionGenerator(source, target);
            generator.Path(RootData.Path).RootOnly().UpdateFields((ctx, sourceFields, targetFields) =>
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
        public async Task ThenAsyncIsAwaitedBeforeExecutionCompletes()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly().ThenAsync(async ctx =>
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

            Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), delete.ItemId);
        }

        [Fact]
        public async Task TargetItemIsResolvedLazilyAndCached()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(RootData, TargetFields);

            var generator = new InstructionGenerator(source, target);
            generator.Path(RootData.Path).RootOnly().Then(ctx =>
            {
                var first = ctx.TargetItem;
                var second = ctx.TargetItem;

                Assert.NotNull(first);
                Assert.Same(first, second);
                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(1, target.GetByIdCalls);
            Assert.Equal(0, target.GetFieldsAsyncCalls);
        }

        [Fact]
        public async Task PathRootItemOverloadUsesSuppliedRootItem()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var context = new TestPathContext();
            var suppliedRoot = ResolvedItem.FromSourceData(source, context, source.GetById(RootData.Id));

            var generator = new InstructionGenerator(source);
            generator.Path(suppliedRoot).RootOnly().Then(ctx =>
            {
                Assert.NotNull(ctx.RootItem);
                Assert.Equal(RootData.Id, ctx.RootItem.Id);
                Assert.Equal(RootData.Path, ctx.RootItem.Path);
                Assert.Equal(RootData.Id, ctx.SourceItem.Id);
                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(1, source.GetByIdCalls);
            Assert.Equal(1, source.GetByIdAsyncCalls);
        }

        [Fact]
        public async Task PathMultipleRootsOverloadProcessesEachPath()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields)
                .AddItem(SecondaryRootData, SecondaryFields);

            var seen = new List<Guid>();
            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path, SecondaryRootData.Path).RootOnly().Then(ctx =>
            {
                seen.Add(ctx.SourceItem.Id);
                return Enumerable.Empty<IInstruction>();
            });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Empty(instructions);
            Assert.Equal(2, seen.Count);
            Assert.Contains(RootData.Id, seen);
            Assert.Contains(SecondaryRootData.Id, seen);
        }

        [Fact]
        public async Task FluentActionChainComposesMultipleOperationsInOrder()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly()
                .When(_ => true)
                .CreateItem(_ => new CreateItemInstruction())
                .UpdateFields(_ => new FieldContainer().SetShared("Title", "Updated"))
                .RenameItem(_ => new RenameItemInstruction { Name = "Renamed" })
                .MoveItem(_ => new MoveItemInstruction { Parent = "{22222222-2222-2222-2222-222222222222}" })
                .ChangeTemplate(_ => new ChangeTemplateInstruction())
                .ResetVersions(_ => new ResetVersionsInstruction())
                .Then(_ => new DeleteItemInstruction { ItemId = RootData.Id.ToString("B").ToUpperInvariant() });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Collection(
                instructions,
                instruction =>
                {
                    var create = Assert.IsType<CreateItemInstruction>(instruction);
                    Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), create.ItemId);
                },
                instruction =>
                {
                    var update = Assert.IsType<UpdateFieldsInstruction>(instruction);
                    Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), update.ItemId);
                    Assert.Equal("Updated", update.Fields.GetShared("Title"));
                },
                instruction =>
                {
                    var rename = Assert.IsType<RenameItemInstruction>(instruction);
                    Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), rename.ItemId);
                    Assert.Equal("Renamed", rename.Name);
                },
                instruction =>
                {
                    var move = Assert.IsType<MoveItemInstruction>(instruction);
                    Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), move.ItemId);
                    Assert.Equal("{22222222-2222-2222-2222-222222222222}", move.Parent);
                },
                instruction =>
                {
                    var change = Assert.IsType<ChangeTemplateInstruction>(instruction);
                    Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), change.ItemId);
                    Assert.Equal(RootData.TemplateId, change.TemplateId);
                },
                instruction =>
                {
                    var reset = Assert.IsType<ResetVersionsInstruction>(instruction);
                    Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), reset.ItemId);
                },
                instruction =>
                {
                    var delete = Assert.IsType<DeleteItemInstruction>(instruction);
                    Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), delete.ItemId);
                });
        }

        [Fact]
        public async Task CreateItemDefaultsItemMetadataFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly().CreateItem(_ => new CreateItemInstruction());

            var instructions = (await generator.ExecuteAsync()).ToList();
            var create = Assert.IsType<CreateItemInstruction>(Assert.Single(instructions));

            Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), create.ItemId);
            Assert.Equal(RootData.Name, create.Name);
            Assert.Equal(RootData.ParentId.ToString("B").ToUpperInvariant(), create.Parent);
            Assert.Equal(RootData.TemplateId, create.TemplateId);
        }

        [Fact]
        public async Task RenameItemDefaultsItemIdFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly().RenameItem(_ => new RenameItemInstruction { Name = "Renamed" });

            var instructions = (await generator.ExecuteAsync()).ToList();
            var rename = Assert.IsType<RenameItemInstruction>(Assert.Single(instructions));

            Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), rename.ItemId);
            Assert.Equal("Renamed", rename.Name);
        }

        [Fact]
        public async Task MoveItemDefaultsItemIdFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly().MoveItem(_ => new MoveItemInstruction { Parent = "{22222222-2222-2222-2222-222222222222}" });

            var instructions = (await generator.ExecuteAsync()).ToList();
            var move = Assert.IsType<MoveItemInstruction>(Assert.Single(instructions));

            Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), move.ItemId);
            Assert.Equal("{22222222-2222-2222-2222-222222222222}", move.Parent);
        }

        [Fact]
        public async Task MoveItemStringOverloadPreservesExplicitItemAndParentValues()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var itemId = "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}";
            var parentId = "{bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb}";

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly().MoveItem(parentId, itemId);

            var instructions = (await generator.ExecuteAsync()).ToList();
            var move = Assert.IsType<MoveItemInstruction>(Assert.Single(instructions));

            Assert.Equal(itemId, move.ItemId);
            Assert.Equal(parentId, move.Parent);
        }

        [Fact]
        public async Task ChangeTemplateDefaultsItemAndTemplateFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly().ChangeTemplate(_ => new ChangeTemplateInstruction());

            var instructions = (await generator.ExecuteAsync()).ToList();
            var change = Assert.IsType<ChangeTemplateInstruction>(Assert.Single(instructions));

            Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), change.ItemId);
            Assert.Equal(RootData.TemplateId, change.TemplateId);
        }

        [Fact]
        public async Task ChangeTemplateStringOverloadPreservesExplicitItemId()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var itemId = "{cccccccc-cccc-cccc-cccc-cccccccccccc}";
            var templateId = "{dddddddd-dddd-dddd-dddd-dddddddddddd}";

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly().ChangeTemplate(templateId, itemId);

            var instructions = (await generator.ExecuteAsync()).ToList();
            var change = Assert.IsType<ChangeTemplateInstruction>(Assert.Single(instructions));

            Assert.Equal(itemId, change.ItemId);
            Assert.Equal(Guid.Parse(templateId), change.TemplateId);
        }

        [Fact]
        public async Task DeleteItemDefaultsItemIdFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly().DeleteItem(_ => new DeleteItemInstruction());

            var instructions = (await generator.ExecuteAsync()).ToList();
            var delete = Assert.IsType<DeleteItemInstruction>(Assert.Single(instructions));

            Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), delete.ItemId);
        }

        [Fact]
        public async Task ResetVersionsDefaultsItemIdFromSourceContext()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly().ResetVersions(_ => new ResetVersionsInstruction());

            var instructions = (await generator.ExecuteAsync()).ToList();
            var reset = Assert.IsType<ResetVersionsInstruction>(Assert.Single(instructions));

            Assert.Equal(RootData.Id.ToString("B").ToUpperInvariant(), reset.ItemId);
        }

        [Fact]
        public async Task ParentAndChildrenUseRepositoryMetadataWithoutLoadingFields()
        {
            var root = RootData;
            var child = new ItemData(
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                root.Id,
                Guid.Parse("44444444-4444-4444-4444-444444444444"),
                "Child",
                "/sitecore/content/Home/Child",
                "/sitecore/content/Home/Child.yml");

            var source = new FakeItemRepository("source")
                .AddItem(root, SourceFields)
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

        [Fact]
        public async Task WhenCanBlockRuleExecution()
        {
            var source = new FakeItemRepository("source")
                .AddItem(RootData, SourceFields);

            var executed = false;
            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly()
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
                .AddItem(RootData, SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly()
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
                .AddItem(RootData, SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(RootData, TargetFields);

            var generator = new InstructionGenerator(source, target);
            generator.Path(RootData.Path).RootOnly()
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
                .AddItem(RootData, SourceFields);

            var executed = false;
            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly()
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
                .AddItem(RootData, SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(RootData.Path).RootOnly()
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
                .AddItem(RootData, SourceFields);
            var target = new FakeItemRepository("target")
                .AddItem(RootData, TargetFields);

            var generator = new InstructionGenerator(source, target);
            generator.Path(RootData.Path).RootOnly()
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

        private static readonly ItemData RootData = new ItemData(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Guid.Empty,
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            "Home",
            "/sitecore/content/Home",
            "/sitecore/content/Home.yml");

        private static readonly FieldContainer SourceFields = new FieldContainer()
            .SetShared("Title", "Source Title");

        private static readonly FieldContainer TargetFields = new FieldContainer()
            .SetShared("Title", "Target Title");

        private static readonly ItemData SecondaryRootData = new ItemData(
            Guid.Parse("55555555-5555-5555-5555-555555555555"),
            Guid.Empty,
            Guid.Parse("66666666-6666-6666-6666-666666666666"),
            "About",
            "/sitecore/content/About",
            "/sitecore/content/About.yml");

        private static readonly FieldContainer SecondaryFields = new FieldContainer()
            .SetShared("Title", "Secondary Title");
    }

    public class ItemFieldSnapshotTests
    {
        [Fact]
        public void ProjectBuildReturnsDetachedMutableContainer()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                new FieldContainer()
                    .SetShared("Title", "Original"));

            var projected = snapshot.Project().Latest().Build();
            projected.SetShared("Title", "Changed");
            projected.SetShared("NewField", "Value");

            Assert.Equal("Original", snapshot.GetShared("Title"));
            Assert.Equal("Changed", projected.GetShared("Title"));
            Assert.False(snapshot.TryGetShared("NewField", out _));
        }

        [Fact]
        public void ProjectLatestNormalizeToLatestBuildsDetachedMultiLanguageContainer()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                new FieldContainer()
                    .SetShared("Title", "Shared Title")
                    .SetUnversioned("en", "Summary", "English summary")
                    .SetUnversioned("fr", "Summary", "French summary")
                    .SetVersioned("en", 1, "Body", "English body v1")
                    .SetVersioned("en", 3, "Body", "English body v3")
                    .SetVersioned("fr", 2, "Body", "French body v2")
                    .SetVersioned("fr", 5, "Body", "French body v5"));

            var projected = snapshot.Project()
                .ForLanguages("en", "fr")
                .Latest()
                .NormalizeToLatest()
                .Build();

            Assert.Equal("Shared Title", projected.GetShared("Title"));
            Assert.Equal("English summary", projected.GetUnversioned("en", "Summary"));
            Assert.Equal("French summary", projected.GetUnversioned("fr", "Summary"));
            Assert.Equal(snapshot.GetVersioned("en", 3, "Body"), projected.GetVersioned("en", "Latest", "Body"));
            Assert.Equal("3", projected.GetVersioned("en", "Latest", "__SrcVer"));
            Assert.Equal(snapshot.GetVersioned("fr", 5, "Body"), projected.GetVersioned("fr", "Latest", "Body"));
            Assert.Equal("5", projected.GetVersioned("fr", "Latest", "__SrcVer"));
            Assert.False(snapshot.TryGetVersioned("en", "Latest", "Body", out _));
        }

        [Fact]
        public void ProjectLatestNormalizeToVersionRetargetsTheLatestVersion()
        {
            var container = new FieldContainer()
                .SetShared("Title", "Shared Title")
                .SetVersioned("en", 1, "Title", "English v1")
                .SetVersioned("en", 4, "Title", "English v4")
                .SetVersioned("fr", 2, "Title", "French v2");

            var projected = container.Project()
                .ForLanguages("en", "fr")
                .Latest()
                .NormalizeToVersion(7, exactMatchOnly: true, keepPaddedVersions: true)
                .Build();

            Assert.Equal("Shared Title", projected.GetShared("Title"));
            Assert.Equal("English v4", projected.GetVersioned("en", "7", "Title"));
            Assert.Equal("4", projected.GetVersioned("en", "7", "__SrcVer"));
            Assert.Equal("true", projected.GetVersioned("en", "7", "__TargetExactMatchOnly"));
            Assert.Equal("true", projected.GetVersioned("en", "7", "__KeepPaddedVersions"));
            Assert.Equal("French v2", projected.GetVersioned("fr", "7", "Title"));
            Assert.Equal("2", projected.GetVersioned("fr", "7", "__SrcVer"));
            Assert.Equal("true", projected.GetVersioned("fr", "7", "__TargetExactMatchOnly"));
            Assert.Equal("true", projected.GetVersioned("fr", "7", "__KeepPaddedVersions"));
        }

        [Fact]
        public void ProjectLatestNormalizeToFirstRetargetsTheLatestVersion()
        {
            var container = new FieldContainer()
                .SetVersioned("en", 1, "Title", "English v1")
                .SetVersioned("en", 4, "Title", "English v4")
                .SetVersioned("fr", 2, "Title", "French v2")
                .SetVersioned("fr", 9, "Title", "French v9");

            var projected = container.Project()
                .ForLanguages("en", "fr")
                .Latest()
                .NormalizeToFirst()
                .Build();

            Assert.Equal("English v4", projected.GetVersioned("en", "First", "Title"));
            Assert.Equal("4", projected.GetVersioned("en", "First", "__SrcVer"));
            Assert.Equal("French v9", projected.GetVersioned("fr", "First", "Title"));
            Assert.Equal("9", projected.GetVersioned("fr", "First", "__SrcVer"));
        }

        [Fact]
        public void ProjectPublishedSelectsFinalVersionAndCanNormalizeToPublished()
        {
            var publishedState = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
            var sourceRepository = new FakeItemRepository("source")
                .MarkFinalState(publishedState)
                .AddItem(
                    new ItemData(
                        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
                        Guid.Empty,
                        Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                        "Home",
                        "/sitecore/content/Home",
                        "/sitecore/content/Home.yml"));

            var context = new TestPathContext();
            context.SourceItem = ResolvedItem.FromSourceData(
                sourceRepository,
                context,
                sourceRepository.GetById(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")));

            var projected = new FieldContainer()
                .SetVersioned("en", 1, "__Workflow state", Guid.NewGuid().ToString("B"))
                .SetVersioned("en", 1, "Title", "Draft")
                .SetVersioned("en", 2, "__Workflow state", publishedState.ToString("B"))
                .SetVersioned("en", 2, "Title", "Published")
                .Project()
                .Published(context)
                .NormalizeToPublished()
                .Build();

            Assert.Equal("Published", projected.GetVersioned("en", "Published", "Title"));
            Assert.Equal("2", projected.GetVersioned("en", "Published", "__SrcVer"));
        }

        [Fact]
        public void ProjectRenameMapAndResetApplyToSelectedVersionsOnly()
        {
            var container = new FieldContainer()
                .SetShared("SharedTitle", "Shared Title")
                .SetVersioned("en", 1, "Title", "English v1")
                .SetVersioned("en", 2, "Title", "English v2")
                .SetVersioned("en", 2, "Subtitle", "Keep this")
                .SetVersioned("fr", 1, "Title", "French v1");

            var projected = container.Project()
                .WithoutShared()
                .ForLanguage("en", (string[])null)
                .Latest()
                .NormalizeToLatest()
                .RenameField("Title", "Heading")
                .MapField("Heading", value => value.ToUpperInvariant(), version: (int?)null)
                .ResetField("Subtitle", version: (int?)null)
                .Build();

            Assert.False(projected.TryGetShared("SharedTitle", out _));
            Assert.Equal("ENGLISH V2", projected.GetVersioned("en", "Latest", "Heading"));
            Assert.Equal(FieldContainer.ResetValue, projected.GetVersioned("en", "Latest", "Subtitle"));
            Assert.False(projected.TryGetVersioned("fr", "Latest", "Heading", out _));
        }
    }

    internal sealed class FakeItemRepository : IItemRepository
    {
        private readonly Dictionary<Guid, ItemData> items = new Dictionary<Guid, ItemData>();
        private readonly Dictionary<string, ItemData> itemsByPath = new Dictionary<string, ItemData>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Guid, List<ItemData>> children = new Dictionary<Guid, List<ItemData>>();
        private readonly Dictionary<Guid, ItemFieldSnapshot> fields = new Dictionary<Guid, ItemFieldSnapshot>();
        private readonly HashSet<Guid> finalStates = new HashSet<Guid>();

        public FakeItemRepository(string databaseName)
        {
            DatabaseName = databaseName;
        }

        public string DatabaseName { get; }

        public int ItemCount => items.Count;

        public int GetByIdCalls { get; private set; }

        public int GetByIdAsyncCalls { get; private set; }

        public int GetByPathCalls { get; private set; }

        public int GetByPathAsyncCalls { get; private set; }

        public int GetChildrenCalls { get; private set; }

        public int GetChildrenAsyncCalls { get; private set; }

        public int GetFieldsAsyncCalls { get; private set; }

        public FakeItemRepository AddItem(ItemData item, FieldContainer fieldContainer = null)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            items[item.Id] = item;
            itemsByPath[item.Path] = item;

            if (item.ParentId != Guid.Empty)
            {
                if (!children.TryGetValue(item.ParentId, out var list))
                {
                    list = new List<ItemData>();
                    children[item.ParentId] = list;
                }

                list.Add(item);
            }

            if (fieldContainer != null)
                fields[item.Id] = ItemFieldSnapshot.FromContainer(fieldContainer);

            return this;
        }

        public FakeItemRepository MarkFinalState(Guid stateId)
        {
            if (stateId != Guid.Empty)
                finalStates.Add(stateId);

            return this;
        }

        public ItemData GetById(Guid id)
        {
            GetByIdCalls++;
            items.TryGetValue(id, out var item);
            return item;
        }

        public IReadOnlyList<ItemData> GetChildren(Guid parentId)
        {
            GetChildrenCalls++;
            return TryGetChildren(parentId);
        }

        public Task<ItemData> GetByIdAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default)
        {
            GetByIdAsyncCalls++;
            return Task.FromResult(TryGetItem(id));
        }

        public Task<ItemData> GetByPathAsync(string path, IPathContext context, CancellationToken cancellationToken = default)
        {
            GetByPathAsyncCalls++;
            return Task.FromResult(TryGetItem(path));
        }

        public Task<IReadOnlyList<ItemData>> GetChildrenAsync(Guid parentId, IPathContext context, CancellationToken cancellationToken = default)
        {
            GetChildrenAsyncCalls++;
            return Task.FromResult(TryGetChildren(parentId));
        }

        public Task<IReadOnlyList<ItemData>> EnumerateScopeAsync(string rootPath, ScopeKind scope, IPathContext executionContext, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ItemData>>(Array.Empty<ItemData>());
        }

        public Task<ItemFieldSnapshot> GetFieldsAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default)
        {
            GetFieldsAsyncCalls++;
            return Task.FromResult(fields.TryGetValue(id, out var snapshot) ? snapshot : ItemFieldSnapshot.Empty);
        }

        public Task<string> GetBlobValueAsync(Guid id, IPathContext context, string language = null, string version = null, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<string>(null);
        }

        public Task<string> GetTemplateNameAsync(Guid templateId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<string>(null);
        }

        public bool TryGetFinalState(Guid stateId, out bool isFinal)
        {
            isFinal = finalStates.Contains(stateId);
            return finalStates.Contains(stateId);
        }

        private ItemData TryGetItem(Guid id)
        {
            items.TryGetValue(id, out var item);
            return item;
        }

        private ItemData TryGetItem(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            itemsByPath.TryGetValue(path, out var item);
            return item;
        }

        private IReadOnlyList<ItemData> TryGetChildren(Guid parentId)
        {
            return children.TryGetValue(parentId, out var list) ? list.ToArray() : Array.Empty<ItemData>();
        }
    }

    internal sealed class TestPathContext : IPathContext
    {
        public IItem SourceItem { get; set; }
        public IItem TargetItem { get; set; }
        public IItem RootItem { get; set; }
        public string RootPath { get; set; } = string.Empty;
        public Guid? RootId { get; set; }
        public bool IncludeRoot { get; set; }
        public bool IncludeChildren { get; set; }
        public bool IncludeDescendants { get; set; }
        public bool EnableFieldCache { get; set; }
        public string Path { get; set; } = string.Empty;
    }
}
