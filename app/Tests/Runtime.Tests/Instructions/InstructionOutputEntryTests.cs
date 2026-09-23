using Nevnet.Sitecore.Migration.Runtime.V3.Instructions;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Nevnet.Sitecore.Migration.Runtime.Tests.Instructions
{
    public sealed class InstructionOutputEntryTests
    {
        [Fact]
        public async Task PublishesCompatibleNdjsonAndReportsCounts()
        {
            using var folder = new TempFolder();
            await using var output = new InstructionOutputEntry(folder.Path, "content");

            output.Instructions.Add(CreateInstruction("First"));
            output.Instructions.Add(new DeleteItemInstruction { ItemId = Guid.NewGuid().ToString("B") });

            var report = await output.SealAndPublishAsync();

            var publication = Assert.Single(report.Files);
            Assert.Equal(System.IO.Path.Combine(folder.Path, "content.ndjson"), publication.Path);
            Assert.Equal(2, publication.InstructionCount);
            Assert.Equal(2, report.InstructionCount);
            Assert.False(publication.ReplacedExistingFile);
            Assert.True(publication.ByteCount > 3);

            var bytes = File.ReadAllBytes(publication.Path);
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3));
            var lines = File.ReadAllLines(publication.Path);
            Assert.Equal(2, lines.Length);
            using var document = JsonDocument.Parse(lines[0]);
            Assert.Equal("CreateItem", document.RootElement.GetProperty("Action").GetString());
            Assert.Equal("First", document.RootElement.GetProperty("Name").GetString());
        }

        [Fact]
        public async Task CreateAcceptsGuidRootedChildPathAsParent()
        {
            using var folder = new TempFolder();
            await using var output = new InstructionOutputEntry(folder.Path, "content");
            var instruction = CreateInstruction("Child");
            instruction.Parent = "{11111111-1111-1111-1111-111111111111}/Data";

            output.Instructions.Add(instruction);
            var report = await output.SealAndPublishAsync();

            Assert.Single(report.Files);
        }

        [Fact]
        public async Task ConcurrentAddRangeBatchesNeverInterleave()
        {
            using var folder = new TempFolder();
            await using var output = new InstructionOutputEntry(folder.Path, "parallel");
            var first = Enumerable.Range(0, 100).Select(index => new TestInstruction("A", index)).ToArray();
            var second = Enumerable.Range(0, 100).Select(index => new TestInstruction("B", index)).ToArray();

            await Task.WhenAll(
                Task.Run(() => output.Instructions.AddRange(first)),
                Task.Run(() => output.Instructions.AddRange(second)));

            var report = await output.SealAndPublishAsync();
            var items = File.ReadAllLines(Assert.Single(report.Files).Path)
                .Select(line => JsonSerializer.Deserialize<TestInstruction>(line))
                .ToArray();

            Assert.Equal(200, items.Length);
            Assert.True(IsBatch(items.Take(100), "A") && IsBatch(items.Skip(100), "B")
                || IsBatch(items.Take(100), "B") && IsBatch(items.Skip(100), "A"));
        }

        [Fact]
        public async Task AdditionalFilesPublishAfterDefaultInCreationOrder()
        {
            using var folder = new TempFolder();
            await using var output = new InstructionOutputEntry(folder.Path, "default");
            output.Instructions.Add(CreateInstruction("Default"));

            await using (var first = output.CreateInstructionFile("first"))
                first.Add(CreateInstruction("First"));
            await using (var second = output.CreateInstructionFile("second"))
                second.Add(CreateInstruction("Second"));

            var report = await output.SealAndPublishAsync();

            Assert.Equal(
                new[] { "default.ndjson", "first.ndjson", "second.ndjson" },
                report.Files.Select(file => System.IO.Path.GetFileName(file.Path)));
        }

        [Fact]
        public async Task OwnedSinkMustBeDisposedBeforeHostPublication()
        {
            using var folder = new TempFolder();
            await using var output = new InstructionOutputEntry(folder.Path, "default");
            output.Instructions.Add(CreateInstruction("Default"));
            output.CreateInstructionFile("forgotten").Add(CreateInstruction("Forgotten"));

            var exception = await Assert.ThrowsAsync<InstructionPublicationException>(
                () => output.SealAndPublishAsync());

            Assert.Empty(exception.CommittedFiles);
            Assert.Empty(Directory.GetFiles(folder.Path, "*.ndjson"));
            Assert.Empty(Directory.GetFiles(folder.Path, "*.tmp"));
        }

        [Fact]
        public async Task ExistingFileRemainsUntilAtomicReplacement()
        {
            using var folder = new TempFolder();
            var finalPath = System.IO.Path.Combine(folder.Path, "content.ndjson");
            File.WriteAllText(finalPath, "old");
            await using var output = new InstructionOutputEntry(folder.Path, "content");
            output.Instructions.Add(CreateInstruction("New"));

            Assert.Equal("old", File.ReadAllText(finalPath));

            var report = await output.SealAndPublishAsync();

            Assert.True(Assert.Single(report.Files).ReplacedExistingFile);
            Assert.Contains("New", File.ReadAllText(finalPath));
        }

        [Fact]
        public async Task AbortPreservesExistingFinalAndRemovesStagingFile()
        {
            using var folder = new TempFolder();
            var finalPath = System.IO.Path.Combine(folder.Path, "content.ndjson");
            File.WriteAllText(finalPath, "old");
            await using var output = new InstructionOutputEntry(folder.Path, "content");
            output.Instructions.Add(CreateInstruction("Unpublished"));

            await output.AbortAsync();

            Assert.Equal("old", File.ReadAllText(finalPath));
            Assert.Empty(Directory.GetFiles(folder.Path, "*.tmp"));
        }

        [Fact]
        public async Task InvalidInstructionFaultsEntryAndPreservesExistingFinal()
        {
            using var folder = new TempFolder();
            var finalPath = System.IO.Path.Combine(folder.Path, "content.ndjson");
            File.WriteAllText(finalPath, "old");
            await using var output = new InstructionOutputEntry(folder.Path, "content");

            Assert.Throws<ArgumentException>(() => output.Instructions.Add(new DeleteItemInstruction()));
            var exception = await Assert.ThrowsAsync<InstructionPublicationException>(
                () => output.SealAndPublishAsync());

            Assert.Empty(exception.CommittedFiles);
            Assert.Equal("old", File.ReadAllText(finalPath));
            Assert.Empty(Directory.GetFiles(folder.Path, "*.tmp"));
        }

        [Fact]
        public async Task PublicationFailureReportsAlreadyCommittedFiles()
        {
            using var folder = new TempFolder();
            var blockedPath = System.IO.Path.Combine(folder.Path, "blocked.ndjson");
            File.WriteAllText(blockedPath, "old");
            await using var output = new InstructionOutputEntry(folder.Path, "default");
            output.Instructions.Add(CreateInstruction("Default"));
            await using (var blocked = output.CreateInstructionFile("blocked"))
                blocked.Add(CreateInstruction("Blocked"));

            using var exclusive = new FileStream(blockedPath, FileMode.Open, FileAccess.Read, FileShare.None);
            var exception = await Assert.ThrowsAsync<InstructionPublicationException>(
                () => output.SealAndPublishAsync());
            exclusive.Dispose();

            Assert.Equal("default.ndjson", System.IO.Path.GetFileName(Assert.Single(exception.CommittedFiles).Path));
            Assert.Equal(blockedPath, exception.FailedPath);
            Assert.Equal("old", File.ReadAllText(blockedPath));
        }

        [Fact]
        public async Task DirectInstructionRejectsCaseAmbiguousExternalFieldMaps()
        {
            using var folder = new TempFolder();
            await using var output = new InstructionOutputEntry(folder.Path, "content");
            var fields = new FieldContainer
            {
                Shared = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["Title"] = "first",
                    ["title"] = "second"
                }
            };

            Assert.Throws<ArgumentException>(() => output.Instructions.Add(new UpdateFieldsInstruction
            {
                ItemId = Guid.NewGuid().ToString("B"),
                Fields = fields
            }));

            await Assert.ThrowsAsync<InstructionPublicationException>(() => output.SealAndPublishAsync());
            Assert.Empty(Directory.GetFiles(folder.Path, "*.ndjson"));
        }

        [Fact]
        public async Task PublicationCancellationRemainsAnOperationCanceledException()
        {
            using var folder = new TempFolder();
            await using var output = new InstructionOutputEntry(folder.Path, "cancelled");
            output.Instructions.Add(CreateInstruction("Cancelled"));
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => output.SealAndPublishAsync(cancellation.Token));

            Assert.False(File.Exists(System.IO.Path.Combine(folder.Path, "cancelled.ndjson")));
            Assert.Empty(Directory.GetFiles(folder.Path, "*.tmp"));
        }

        private static CreateItemInstruction CreateInstruction(string name)
        {
            return new CreateItemInstruction
            {
                ItemId = Guid.NewGuid().ToString("B"),
                Name = name,
                Parent = Guid.NewGuid().ToString("B"),
                TemplateId = Guid.NewGuid()
            };
        }

        private static bool IsBatch(IEnumerable<TestInstruction> items, string batch)
        {
            return items.Select((item, index) => item.Batch == batch && item.Sequence == index).All(value => value);
        }

        public sealed class TestInstruction : IInstruction
        {
            public TestInstruction()
            {
            }

            public TestInstruction(string batch, int sequence)
            {
                Batch = batch;
                Sequence = sequence;
            }

            public string Action { get; set; } = "Test";
            public string Batch { get; set; }
            public int Sequence { get; set; }
        }

        private sealed class TempFolder : IDisposable
        {
            public TempFolder()
            {
                Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "migration-instructions-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path);
            }

            public string Path { get; }

            public void Dispose()
            {
                try
                {
                    if (Directory.Exists(Path))
                        Directory.Delete(Path, recursive: true);
                }
                catch
                {
                }
            }
        }
    }
}
