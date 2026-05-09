using Nevnet.Sitecore.Migration.Sdk.Instructions;
using System;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Hosting
{
    public sealed class MigrationBatchEntry
    {
        public MigrationBatchEntry(string name, Action<IMigrationBuilder> configure)
            : this(name, ToAsync(configure))
        {
        }

        public MigrationBatchEntry(string name, Func<IMigrationBuilder, Task> configure)
        {
            Name = name;
            Configure = configure ?? throw new ArgumentNullException(nameof(configure));
        }

        public string Name { get; }
        public Func<IMigrationBuilder, Task> Configure { get; }

        public static MigrationBatchEntry Create(string name, Action<IMigrationBuilder> configure)
        {
            return new MigrationBatchEntry(name, configure);
        }

        public static MigrationBatchEntry Create(string name, Func<IMigrationBuilder, Task> configure)
        {
            return new MigrationBatchEntry(name, configure);
        }

        private static Func<IMigrationBuilder, Task> ToAsync(Action<IMigrationBuilder> configure)
        {
            if (configure == null)
                throw new ArgumentNullException(nameof(configure));

            return builder =>
            {
                configure(builder);
                return Task.CompletedTask;
            };
        }
    }
}
