using Nevnet.Sitecore.Migration.Sdk;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Instructions
{
    public sealed class InstructionOutputEntry : IAsyncDisposable
    {
        private readonly object sync = new object();
        private readonly List<InstructionFile> additionalFiles = new List<InstructionFile>();
        private readonly HashSet<string> finalPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly InstructionFile defaultFile;
        private bool completionStarted;
        private bool published;
        private Task<InstructionPublicationReport> completionTask;

        public InstructionOutputEntry(string outputDirectory, string defaultOutputName)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory))
                throw new ArgumentException("An instruction output directory is required.", nameof(outputDirectory));

            OutputDirectory = Path.GetFullPath(outputDirectory);
            Directory.CreateDirectory(OutputDirectory);
            defaultFile = CreateFile(defaultOutputName);
            Instructions = defaultFile;
        }

        public string OutputDirectory { get; }
        public IInstructionSink Instructions { get; }

        public IOwnedInstructionSink CreateInstructionFile(string name)
        {
            lock (sync)
            {
                if (completionStarted)
                    throw new InvalidOperationException("Additional instruction files cannot be created after output completion starts.");

                var file = CreateFile(name);
                additionalFiles.Add(file);
                return file;
            }
        }

        public Task<InstructionPublicationReport> SealAndPublishAsync(CancellationToken cancellationToken = default)
        {
            lock (sync)
            {
                if (completionTask != null)
                    return completionTask;

                completionStarted = true;
                completionTask = SealAndPublishCoreAsync(cancellationToken);
                return completionTask;
            }
        }

        public Task AbortAsync()
        {
            InstructionFile[] files;
            lock (sync)
            {
                completionStarted = true;
                files = AllFiles().ToArray();
            }

            return AbortFilesAsync(files);
        }

        public async ValueTask DisposeAsync()
        {
            if (!published)
                await AbortAsync().ConfigureAwait(false);
        }

        private async Task<InstructionPublicationReport> SealAndPublishCoreAsync(CancellationToken cancellationToken)
        {
            var committed = new List<InstructionFilePublication>();
            InstructionFile activeFile = null;

            try
            {
                await defaultFile.SealAsync().ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                foreach (var additionalFile in additionalFiles)
                {
                    await additionalFile.AwaitOwnedSinkCompletionAsync().ConfigureAwait(false);
                    cancellationToken.ThrowIfCancellationRequested();
                }

                foreach (var file in AllFiles())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    activeFile = file;
                    committed.Add(file.Publish());
                }

                published = true;
                return new InstructionPublicationReport(committed);
            }
            catch (OperationCanceledException)
            {
                await AbortFilesAsync(AllFiles()).ConfigureAwait(false);
                throw;
            }
            catch (Exception exception)
            {
                await AbortFilesAsync(AllFiles()).ConfigureAwait(false);
                var failedPath = activeFile?.FinalPath;
                throw new InstructionPublicationException(
                    BuildFailureMessage(committed, failedPath),
                    exception,
                    committed,
                    failedPath);
            }
        }

        private InstructionFile CreateFile(string name)
        {
            var fileName = InstructionOutputName.GetFileName(name);
            var finalPath = Path.GetFullPath(Path.Combine(OutputDirectory, fileName));
            if (!IsContainedBy(OutputDirectory, finalPath))
                throw new ArgumentException("The instruction output name resolves outside the output directory.", nameof(name));
            if (!finalPaths.Add(finalPath))
                throw new InvalidOperationException($"An instruction output already resolves to '{fileName}'.");

            try
            {
                return new InstructionFile(finalPath);
            }
            catch
            {
                finalPaths.Remove(finalPath);
                throw;
            }
        }

        private IEnumerable<InstructionFile> AllFiles()
        {
            yield return defaultFile;
            foreach (var additionalFile in additionalFiles)
                yield return additionalFile;
        }

        private static async Task AbortFilesAsync(IEnumerable<InstructionFile> files)
        {
            foreach (var file in files)
                await file.AbortAsync().ConfigureAwait(false);
        }

        private static bool IsContainedBy(string directory, string path)
        {
            var root = directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            return path.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildFailureMessage(IReadOnlyCollection<InstructionFilePublication> committed, string failedPath)
        {
            var suffix = string.IsNullOrWhiteSpace(failedPath)
                ? string.Empty
                : $" while processing '{failedPath}'";
            return $"Instruction output publication failed{suffix}. {committed.Count} file(s) were already committed.";
        }
    }
}
