using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Yaml.Source;

namespace Nevnet.Sitecore.Migration.Yaml.Benchmarks
{
    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            var corpus = ReadOption(args, "--corpus");
            var output = ReadOption(args, "--output");
            var temp = Path.Combine(Path.GetTempPath(), "Nevnet.Sitecore.Migration", "yaml-benchmarks", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                var parser = new YamlSourceParser();
                var small = Write(temp, "small.yml", Item("Value: Hello"));
                var multilingual = Write(temp, "multilingual.yml", MultilingualItem());
                var largeBlob = Write(temp, "large-blob.yml", Item("Value: |\n    " + new string('A', 1024 * 1024), "Blob"));

                await parser.ParseAsync(small).ConfigureAwait(false);
                var measurements = new List<Measurement>
                {
                    await MeasureAsync("small-full", 50, () => parser.ParseAsync(small)).ConfigureAwait(false),
                    await MeasureAsync("multilingual-full", 30, () => parser.ParseAsync(multilingual)).ConfigureAwait(false),
                    await MeasureAsync("large-blob-skipped", 5, () => parser.ParseAsync(largeBlob)).ConfigureAwait(false),
                    await MeasureAsync("large-blob-requested", 5, () => parser.ParseAsync(largeBlob, includeBlobValues: true)).ConfigureAwait(false)
                };

                if (!string.IsNullOrWhiteSpace(corpus) && Directory.Exists(corpus))
                {
                    var files = Directory.EnumerateFiles(corpus, "*.*", SearchOption.AllDirectories)
                        .Where(path => string.Equals(Path.GetExtension(path), ".yml", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(Path.GetExtension(path), ".yaml", StringComparison.OrdinalIgnoreCase))
                        .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                        .ToArray();
                    measurements.Add(await MeasureAsync(
                        "corpus-headers",
                        1,
                        async () =>
                        {
                            foreach (var file in files)
                                await parser.ParseHeaderAsync(file).ConfigureAwait(false);
                        },
                        files.Length).ConfigureAwait(false));
                }

                var report = new
                {
                    schemaVersion = 1,
                    measuredUtc = DateTime.UtcNow,
                    runtime = Environment.Version.ToString(),
                    corpus = string.IsNullOrWhiteSpace(corpus) ? null : Path.GetFullPath(corpus),
                    measurements
                };
                var json = JsonSerializer.Serialize(report, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });
                if (!string.IsNullOrWhiteSpace(output))
                {
                    var fullOutput = Path.GetFullPath(output);
                    Directory.CreateDirectory(Path.GetDirectoryName(fullOutput));
                    File.WriteAllText(fullOutput, json, new UTF8Encoding(false));
                }
                Console.WriteLine(json);
                return 0;
            }
            finally
            {
                Directory.Delete(temp, true);
            }
        }

        private static async Task<Measurement> MeasureAsync(
            string name,
            int iterations,
            Func<Task> operation,
            int itemsPerIteration = 1)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
            var stopwatch = Stopwatch.StartNew();
            for (var index = 0; index < iterations; index++)
                await operation().ConfigureAwait(false);
            stopwatch.Stop();
            var allocated = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
            var itemCount = checked(iterations * itemsPerIteration);
            return new Measurement
            {
                Name = name,
                Iterations = iterations,
                ItemCount = itemCount,
                ElapsedMilliseconds = stopwatch.Elapsed.TotalMilliseconds,
                ItemsPerSecond = itemCount / stopwatch.Elapsed.TotalSeconds,
                AllocatedBytes = allocated,
                AllocatedBytesPerItem = itemCount == 0 ? 0 : allocated / itemCount
            };
        }

        private static string ReadOption(string[] args, string name)
        {
            for (var index = 0; index < args.Length - 1; index++)
                if (string.Equals(args[index], name, StringComparison.OrdinalIgnoreCase))
                    return args[index + 1];
            return null;
        }

        private static string Write(string directory, string name, string contents)
        {
            var path = Path.Combine(directory, name);
            File.WriteAllText(path, contents, new UTF8Encoding(false));
            return path;
        }

        private static string Item(string valueLine, string hint = "Text")
        {
            return "---\n" +
                "ID: \"11111111-1111-1111-1111-111111111111\"\n" +
                "Parent: \"00000000-0000-0000-0000-000000000000\"\n" +
                "Template: \"22222222-2222-2222-2222-222222222222\"\n" +
                "Path: /sitecore/content/Item\n" +
                "SharedFields:\n" +
                "- ID: \"33333333-3333-3333-3333-333333333333\"\n" +
                "  Hint: " + hint + "\n" +
                "  " + valueLine + "\n";
        }

        private static string MultilingualItem()
        {
            return Item("Value: Shared") +
                "Languages:\n" +
                "- Language: en\n" +
                "  Versions:\n" +
                "  - Version: 1\n" +
                "    Fields:\n" +
                "    - ID: \"44444444-4444-4444-4444-444444444444\"\n" +
                "      Hint: Title\n" +
                "      Value: English\n" +
                "- Language: fr-CA\n" +
                "  Versions:\n" +
                "  - Version: 1\n" +
                "    Fields:\n" +
                "    - ID: \"55555555-5555-5555-5555-555555555555\"\n" +
                "      Hint: Title\n" +
                "      Value: French\n";
        }

        private sealed class Measurement
        {
            public string Name { get; set; }
            public int Iterations { get; set; }
            public int ItemCount { get; set; }
            public double ElapsedMilliseconds { get; set; }
            public double ItemsPerSecond { get; set; }
            public long AllocatedBytes { get; set; }
            public long AllocatedBytesPerItem { get; set; }
        }
    }
}
