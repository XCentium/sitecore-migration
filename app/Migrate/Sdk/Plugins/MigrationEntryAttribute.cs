using System;

namespace Nevnet.Sitecore.Migration.Sdk.Plugins
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class MigrationEntryAttribute : Attribute
    {
        public MigrationEntryAttribute(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A migration entry name is required.", nameof(name));

            Name = name.Trim();
        }

        public string Name { get; }
        public string Description { get; set; }
    }
}
