using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Instructions;
using Nevnet.Sitecore.Migration.Plugins;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Tasks
{
    public sealed class GenerateInstructionsTask
    {
        private const int FlushInterval = 100;
        private const int FlushToDiskInterval = 500;
        private const int LogInterval = 1000;
        private readonly ILogger<GenerateInstructionsTask> logger;

        public GenerateInstructionsTask(ILogger<GenerateInstructionsTask> logger)
        {
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task RunAsync(IItemRepository sourceRepository, string fileName, string pluginAssemblyPath = null, string entryPoint = null, IItemRepository targetRepository = null)
        {
            if (sourceRepository == null)
                throw new ArgumentNullException(nameof(sourceRepository));

            var generator = new InstructionGenerator(sourceRepository, targetRepository);

            generator = await MigrationPluginInvoker.InvokeAsync(generator, pluginAssemblyPath, entryPoint).ConfigureAwait(false);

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
                    logger.LogInformation("Generated {InstructionCount} instruction(s) ({BytesWritten} byte(s)) to {OutputFile}.", written, stream.Position, fileName);
            }

            await writer.FlushAsync().ConfigureAwait(false);
            stream.Flush(flushToDisk: true);
            logger.LogInformation("Generated {InstructionCount} instruction(s) ({BytesWritten} byte(s)) to {OutputFile}.", written, stream.Position, fileName);
        }
    }
}
