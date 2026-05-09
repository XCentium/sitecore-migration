using System;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class InstructionGeneratorValidationTests
    {
        [Fact]
        public void PathNullThrows()
        {
            var source = new FakeItemRepository("source");
            var generator = new InstructionGenerator(source);

            Assert.Throws<ArgumentException>(() => generator.Path((string)null));
        }

        [Fact]
        public void PathEmptyThrows()
        {
            var source = new FakeItemRepository("source");
            var generator = new InstructionGenerator(source);

            Assert.Throws<ArgumentException>(() => generator.Path(string.Empty));
        }

        [Fact]
        public void MoveItemRejectsEmptyParentId()
        {
            var source = new FakeItemRepository("source");
            var generator = new InstructionGenerator(source);

            Assert.Throws<ArgumentException>(() => generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().MoveItem(string.Empty));
        }

        [Fact]
        public void RenameItemRejectsEmptyNewName()
        {
            var source = new FakeItemRepository("source");
            var generator = new InstructionGenerator(source);

            Assert.Throws<ArgumentException>(() => generator.Path(InstructionGeneratorTestData.RootData.Path).RootOnly().RenameItem(string.Empty));
        }
    }
}
