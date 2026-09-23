using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Instructions
{
    public sealed class InstructionFile : IOwnedInstructionSink
    {
        private const int FlushInterval = 100;
        private const int FlushToDiskInterval = 500;
        private static readonly Encoding OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private readonly object sync = new object();
        private FileStream stream;
        private StreamWriter writer;
        private InstructionFileState state;
        private Exception failure;
        private Task sealTask;
        private long instructionCount;
        private long byteCount;

        internal InstructionFile(string finalPath)
        {
            if (string.IsNullOrWhiteSpace(finalPath))
                throw new ArgumentException("A final instruction file path is required.", nameof(finalPath));

            FinalPath = Path.GetFullPath(finalPath);
            var directory = Path.GetDirectoryName(FinalPath);
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("The final instruction file must have a parent directory.", nameof(finalPath));

            Directory.CreateDirectory(directory);
            StagingPath = CreateStagingPath(directory, Path.GetFileName(FinalPath));
            stream = new FileStream(StagingPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 16384, useAsync: true);
            writer = new StreamWriter(stream, OutputEncoding, 4096);
            state = InstructionFileState.Open;
        }

        public string FinalPath { get; }
        public string StagingPath { get; }

        public long InstructionCount
        {
            get
            {
                lock (sync)
                    return instructionCount;
            }
        }

        public void Add(IInstruction instruction)
        {
            lock (sync)
            {
                EnsureWritable();
                WriteInstruction(instruction);
            }
        }

        public void AddRange(IEnumerable<IInstruction> instructions)
        {
            if (instructions == null)
                throw new ArgumentNullException(nameof(instructions));

            lock (sync)
            {
                EnsureWritable();
                try
                {
                    foreach (var instruction in instructions)
                        WriteInstructionCore(instruction);
                }
                catch (Exception exception)
                {
                    Fault(exception);
                    throw;
                }
            }
        }

        public ValueTask DisposeAsync()
        {
            return new ValueTask(SealAsync());
        }

        internal bool IsOwnedSinkComplete
        {
            get
            {
                lock (sync)
                    return state == InstructionFileState.Sealing
                        || state == InstructionFileState.Sealed
                        || state == InstructionFileState.Published;
            }
        }

        internal Task SealAsync()
        {
            lock (sync)
            {
                if (state == InstructionFileState.Sealed || state == InstructionFileState.Published)
                    return Task.CompletedTask;
                if (state == InstructionFileState.Sealing)
                    return sealTask;
                if (state == InstructionFileState.Aborted)
                    return Task.FromException(new ObjectDisposedException(nameof(InstructionFile), "The instruction file was aborted."));
                if (state == InstructionFileState.Faulted)
                    return Task.FromException(failure ?? new IOException("The instruction file is faulted."));

                state = InstructionFileState.Sealing;
                sealTask = SealCoreAsync();
                return sealTask;
            }
        }

        internal Task AwaitOwnedSinkCompletionAsync()
        {
            lock (sync)
            {
                if (state == InstructionFileState.Open)
                    return Task.FromException(new InvalidOperationException($"The owned instruction sink '{FinalPath}' was not disposed."));
                if (state == InstructionFileState.Sealing)
                    return sealTask;
                if (state == InstructionFileState.Sealed || state == InstructionFileState.Published)
                    return Task.CompletedTask;
                if (state == InstructionFileState.Faulted)
                    return Task.FromException(failure ?? new IOException("The instruction file is faulted."));

                return Task.FromException(new ObjectDisposedException(nameof(InstructionFile), "The instruction file was aborted."));
            }
        }

        internal InstructionFilePublication Publish()
        {
            lock (sync)
            {
                if (state != InstructionFileState.Sealed)
                    throw new InvalidOperationException($"The instruction file '{FinalPath}' must be sealed before publication.");

                var replacedExistingFile = File.Exists(FinalPath);
                var publication = new InstructionFilePublication(FinalPath, instructionCount, byteCount, replacedExistingFile);
                if (replacedExistingFile)
                    File.Replace(StagingPath, FinalPath, destinationBackupFileName: null);
                else
                    File.Move(StagingPath, FinalPath);

                state = InstructionFileState.Published;
                return publication;
            }
        }

        internal Task AbortAsync()
        {
            Task pendingSeal;
            lock (sync)
            {
                if (state == InstructionFileState.Published || state == InstructionFileState.Aborted)
                    return Task.CompletedTask;

                pendingSeal = state == InstructionFileState.Sealing ? sealTask : null;
                if (pendingSeal == null)
                {
                    CloseWritersIgnoringErrors();
                    state = InstructionFileState.Aborted;
                }
            }

            return AbortCoreAsync(pendingSeal);
        }

        private async Task SealCoreAsync()
        {
            Exception sealFailure = null;
            try
            {
                await writer.FlushAsync().ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
                byteCount = stream.Length;
            }
            catch (Exception exception)
            {
                sealFailure = exception;
            }
            finally
            {
                try
                {
                    writer.Dispose();
                }
                catch (Exception exception)
                {
                    sealFailure ??= exception;
                }

                writer = null;
                stream = null;
            }

            lock (sync)
            {
                if (sealFailure == null)
                {
                    state = InstructionFileState.Sealed;
                }
                else
                {
                    failure = sealFailure;
                    state = InstructionFileState.Faulted;
                }
            }

            if (sealFailure != null)
                throw sealFailure;
        }

        private async Task AbortCoreAsync(Task pendingSeal)
        {
            if (pendingSeal != null)
            {
                try
                {
                    await pendingSeal.ConfigureAwait(false);
                }
                catch
                {
                }

                lock (sync)
                {
                    if (state != InstructionFileState.Published)
                        state = InstructionFileState.Aborted;
                }
            }

            TryDeleteStagingFile();
        }

        private void WriteInstruction(IInstruction instruction)
        {
            try
            {
                WriteInstructionCore(instruction);
            }
            catch (Exception exception)
            {
                Fault(exception);
                throw;
            }
        }

        private void WriteInstructionCore(IInstruction instruction)
        {
            InstructionValidation.Validate(instruction);
            var line = JsonSerializer.Serialize(instruction, instruction.GetType(), SerializerOptions);
            writer.WriteLine(line);
            instructionCount++;

            if ((instructionCount % FlushInterval) == 0)
                writer.Flush();
            if ((instructionCount % FlushToDiskInterval) == 0)
                stream.Flush(flushToDisk: true);
        }

        private void Fault(Exception exception)
        {
            failure = exception;
            state = InstructionFileState.Faulted;
            CloseWritersIgnoringErrors();
        }

        private void EnsureWritable()
        {
            if (state == InstructionFileState.Open)
                return;
            if (state == InstructionFileState.Faulted)
                throw new InvalidOperationException("The instruction file is faulted and cannot accept more instructions.", failure);

            throw new ObjectDisposedException(nameof(InstructionFile), "The instruction file no longer accepts instructions.");
        }

        private void CloseWritersIgnoringErrors()
        {
            try
            {
                writer?.Dispose();
            }
            catch
            {
            }

            try
            {
                stream?.Dispose();
            }
            catch
            {
            }

            writer = null;
            stream = null;
        }

        private void TryDeleteStagingFile()
        {
            try
            {
                if (File.Exists(StagingPath))
                    File.Delete(StagingPath);
            }
            catch
            {
            }
        }

        private static string CreateStagingPath(string directory, string finalFileName)
        {
            while (true)
            {
                var path = Path.Combine(directory, $".{finalFileName}.{Guid.NewGuid():N}.tmp");
                if (!File.Exists(path))
                    return path;
            }
        }

        private enum InstructionFileState
        {
            Open,
            Sealing,
            Sealed,
            Published,
            Faulted,
            Aborted
        }
    }
}
