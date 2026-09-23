using System;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Xunit;

namespace Nevnet.Sitecore.Migration.Sdk.Tests
{
    public sealed class InstructionContractTests
    {
        [Fact]
        public void CreateItemCopiesMetadataAndAllowsOnePropertyOverride()
        {
            var item = Item();
            var replacementParent = Guid.NewGuid().ToString("B").ToUpperInvariant();

            var instruction = item.CreateItem(parentId: replacementParent);

            Assert.Equal(item.Id.ToString("B").ToUpperInvariant(), instruction.ItemId);
            Assert.Equal(item.Name, instruction.Name);
            Assert.Equal(replacementParent, instruction.Parent);
            Assert.Equal(item.TemplateId, instruction.TemplateId);
        }

        [Fact]
        public void CreateItemWithEmptyFieldsEmitsOnlyCreate()
        {
            var sink = new RecordingSink();

            sink.CreateItemWithFields(Item(), new FieldContainer());

            Assert.IsType<CreateItemInstruction>(Assert.Single(sink.Instructions));
        }

        [Fact]
        public void CreateItemWithFieldsEmitsAdjacentCreateAndUpdate()
        {
            var sink = new RecordingSink();
            var fields = new FieldContainer().SetShared("Title", "Example");

            sink.CreateItemWithFields(Item(), fields);

            Assert.Collection(
                sink.Instructions,
                instruction => Assert.IsType<CreateItemInstruction>(instruction),
                instruction => Assert.IsType<UpdateFieldsInstruction>(instruction));
        }

        [Fact]
        public void KnownValueHelpersDoNotRequireAQueryOrIndexedItem()
        {
            var sink = new RecordingSink();
            var itemId = Guid.NewGuid().ToString("B");
            var parentId = Guid.NewGuid().ToString("B");
            var templateId = Guid.NewGuid();
            var fields = new FieldContainer().SetShared("Title", "Example");

            sink.CreateItemWithFields(itemId, "Example", parentId, templateId, fields);
            sink.RenameItem(itemId, "Renamed");
            sink.MoveItem(itemId, parentId);
            sink.ChangeTemplate(itemId, templateId);
            sink.ResetVersions(itemId);
            sink.DeleteItem(itemId);

            Assert.Collection(
                sink.Instructions,
                instruction => Assert.IsType<CreateItemInstruction>(instruction),
                instruction => Assert.IsType<UpdateFieldsInstruction>(instruction),
                instruction => Assert.IsType<RenameItemInstruction>(instruction),
                instruction => Assert.IsType<MoveItemInstruction>(instruction),
                instruction => Assert.IsType<ChangeTemplateInstruction>(instruction),
                instruction => Assert.IsType<ResetVersionsInstruction>(instruction),
                instruction => Assert.IsType<DeleteItemInstruction>(instruction));
        }

        private static IndexedItem Item()
        {
            return new IndexedItem(
                "source",
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                "Example",
                "/sitecore/content/Example");
        }

        private sealed class RecordingSink : IInstructionSink
        {
            public List<IInstruction> Instructions { get; } = new List<IInstruction>();

            public void Add(IInstruction instruction) => Instructions.Add(instruction);

            public void AddRange(IEnumerable<IInstruction> instructions) => Instructions.AddRange(instructions);
        }
    }
}
