using Nevnet.Sitecore.Migration.Runtime.V3.Instructions;
using System;
using Xunit;

namespace Nevnet.Sitecore.Migration.Runtime.Tests.Instructions
{
    public sealed class InstructionOutputNameTests
    {
        [Theory]
        [InlineData("../content")]
        [InlineData("..\\content")]
        [InlineData(".")]
        [InlineData("..")]
        [InlineData("C:\\content")]
        [InlineData("CON")]
        public void RejectsUnsafeNames(string name)
        {
            Assert.Throws<ArgumentException>(() => InstructionOutputName.GetFileName(name));
        }

        [Fact]
        public void NormalizesInvalidCharactersAndAddsNdjsonSuffix()
        {
            Assert.Equal("copy_content.ndjson", InstructionOutputName.GetFileName(" copy:content "));
        }

        [Fact]
        public async System.Threading.Tasks.Task RejectsNormalizedDuplicateImmediately()
        {
            var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "migration-instructions-" + Guid.NewGuid().ToString("N"));
            try
            {
                await using var output = new InstructionOutputEntry(folder, "copy:content");

                Assert.Throws<InvalidOperationException>(() => output.CreateInstructionFile("copy?content"));
            }
            finally
            {
                try
                {
                    if (System.IO.Directory.Exists(folder))
                        System.IO.Directory.Delete(folder, recursive: true);
                }
                catch
                {
                }
            }
        }
    }
}
