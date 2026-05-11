using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Runtime.Tasks
{
    public sealed class GenerateInstructionsTask
    {
        private const int FlushInterval = 100;
        private const int FlushToDiskInterval = 500;
        private const int LogInterval = 1000;
        private readonly ILogger logger;

        public GenerateInstructionsTask(ILogger logger = null)
        {
            this.logger = logger;
        }

        public Task RunAsync(IItemRepository sourceRepository, string fileName, Action<IMigrationBuilder> configure, IItemRepository targetRepository = null)
        {
            if (configure == null)
                throw new ArgumentNullException(nameof(configure));

            return RunAsync(sourceRepository, fileName, builder =>
            {
                configure(builder);
                return Task.CompletedTask;
            }, targetRepository);
        }

        public async Task RunAsync(IItemRepository sourceRepository, string fileName, Func<IMigrationBuilder, Task> configure, IItemRepository targetRepository = null)
        {
            if (sourceRepository == null)
                throw new ArgumentNullException(nameof(sourceRepository));

            if (string.IsNullOrWhiteSpace(fileName))
                throw new ArgumentException("An output file path is required.", nameof(fileName));

            if (configure == null)
                throw new ArgumentNullException(nameof(configure));

            var generator = new InstructionGenerator(sourceRepository, targetRepository);
            await configure(generator).ConfigureAwait(false);

            using var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.Read, bufferSize: 16384, useAsync: true);
            using var writer = new StreamWriter(stream, Encoding.UTF8, bufferSize: 4096);
            var written = 0;
            var options = new JsonSerializerOptions
            {
                //WriteIndented = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            await foreach (var instruction in generator.ExecuteStreamingAsync())
            {
                var line = JsonSerializer.Serialize(instruction, instruction.GetType(), options);
                await writer.WriteLineAsync(line).ConfigureAwait(false);
                written++;

                if ((written % FlushInterval) == 0)
                    await writer.FlushAsync().ConfigureAwait(false);

                if ((written % FlushToDiskInterval) == 0)
                    stream.Flush(flushToDisk: true);

                if ((written % LogInterval) == 0)
                    logger?.LogInformation("Generated {InstructionCount} instruction(s) ({BytesWritten} byte(s)) to {OutputFile}.", written, stream.Position, fileName);
            }

            await writer.FlushAsync().ConfigureAwait(false);
            stream.Flush(flushToDisk: true);
            logger?.LogInformation("Generated {InstructionCount} instruction(s) ({BytesWritten} byte(s)) to {OutputFile}.", written, stream.Position, fileName);
        }
    }
}
