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
        private readonly ILogger<GenerateInstructionsTask> logger;

        public GenerateInstructionsTask(ILogger<GenerateInstructionsTask> logger)
        {
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task RunAsync(ISourceRepository sourceRepository, string fileName, string downloadHostValue = null, string pluginAssemblyPath = null, string entryPoint = null)
        {
            if (sourceRepository == null)
                throw new ArgumentNullException(nameof(sourceRepository));

            var generator = new InstructionGenerator(sourceRepository, downloadHostValue);

            generator = await MigrationPluginInvoker.InvokeAsync(generator, pluginAssemblyPath, entryPoint).ConfigureAwait(false);

            var instructions = await generator.ExecuteAsync().ConfigureAwait(false);

            using var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None);
            using var writer = new StreamWriter(stream, Encoding.UTF8);
            var options = new JsonSerializerOptions
            {
                //WriteIndented = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            foreach (var instruction in instructions)
                writer.WriteLine(JsonSerializer.Serialize(instruction, instruction.GetType(), options));
        }
    }
}
