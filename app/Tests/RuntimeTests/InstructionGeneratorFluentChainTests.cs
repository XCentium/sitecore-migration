using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorFluentChainTests
    {
        [Fact]
        public async Task FluentActionChainComposesMultipleOperationsInOrder()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var generator = new InstructionGenerator(source);
            generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly()
                .When(_ => true)
                .CreateItem(_ => new CreateItemInstruction())
                .UpdateFields(_ => new FieldContainer().SetShared("Title", "Updated"))
                .RenameItem(_ => new RenameItemInstruction { Name = "Renamed" })
                .MoveItem(_ => new MoveItemInstruction { Parent = "{22222222-2222-2222-2222-222222222222}" })
                .ChangeTemplate(_ => new ChangeTemplateInstruction())
                .ResetVersions(_ => new ResetVersionsInstruction())
                .Then(_ => new DeleteItemInstruction { ItemId = InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant() });

            var instructions = (await generator.ExecuteAsync()).ToList();

            Assert.Collection(
                instructions,
                instruction =>
                {
                    var create = Assert.IsType<CreateItemInstruction>(instruction);
                    Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), create.ItemId);
                },
                instruction =>
                {
                    var update = Assert.IsType<UpdateFieldsInstruction>(instruction);
                    Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), update.ItemId);
                    Assert.Equal("Updated", update.Fields.GetShared("Title"));
                },
                instruction =>
                {
                    var rename = Assert.IsType<RenameItemInstruction>(instruction);
                    Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), rename.ItemId);
                    Assert.Equal("Renamed", rename.Name);
                },
                instruction =>
                {
                    var move = Assert.IsType<MoveItemInstruction>(instruction);
                    Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), move.ItemId);
                    Assert.Equal("{22222222-2222-2222-2222-222222222222}", move.Parent);
                },
                instruction =>
                {
                    var change = Assert.IsType<ChangeTemplateInstruction>(instruction);
                    Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), change.ItemId);
                    Assert.Equal(InstructionGeneratorTestData.RootData.TemplateId, change.TemplateId);
                },
                instruction =>
                {
                    var reset = Assert.IsType<ResetVersionsInstruction>(instruction);
                    Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), reset.ItemId);
                },
                instruction =>
                {
                    var delete = Assert.IsType<DeleteItemInstruction>(instruction);
                    Assert.Equal(InstructionGeneratorTestData.RootData.Id.ToString("B").ToUpperInvariant(), delete.ItemId);
                });
        }
    }
}
