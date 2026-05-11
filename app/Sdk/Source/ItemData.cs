using System;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public sealed class ItemData
    {
        public ItemData(Guid id, Guid parentId, Guid templateId, string name, string path, string filePath)
        {
            Id = id;
            ParentId = parentId;
            TemplateId = templateId;
            Name = name ?? string.Empty;
            Path = path ?? string.Empty;
            FilePath = filePath ?? string.Empty;
        }

        public Guid Id { get; }
        public Guid ParentId { get; }
        public Guid TemplateId { get; }
        public string Name { get; }
        public string Path { get; }
        public string FilePath { get; }
    }
}
