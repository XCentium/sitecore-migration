using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Instructions;
using Nevnet.Sitecore.Migration.Plugins;
using Nevnet.Sitecore.Migration.Source;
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
        private const int FlushInterval = 500;
        private const int LogInterval = 1000;
        private readonly ILogger<GenerateInstructionsTask> logger;

        public GenerateInstructionsTask(ILogger<GenerateInstructionsTask> logger)
        {
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task RunAsync(ISourceRepository sourceRepository, string fileName, string pluginAssemblyPath = null, string entryPoint = null)
        {
            if (sourceRepository == null)
                throw new ArgumentNullException(nameof(sourceRepository));

            var generator = new InstructionGenerator(sourceRepository);

            generator = await MigrationPluginInvoker.InvokeAsync(generator, pluginAssemblyPath, entryPoint).ConfigureAwait(false);

            using var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 65536, useAsync: true);
            using var writer = new StreamWriter(stream, Encoding.UTF8);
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

                if ((written % LogInterval) == 0)
                    logger.LogInformation("Generated {InstructionCount} instruction(s) to {OutputFile}.", written, fileName);
            }

            await writer.FlushAsync().ConfigureAwait(false);
            logger.LogInformation("Generated {InstructionCount} instruction(s) to {OutputFile}.", written, fileName);
        }
    }
}
