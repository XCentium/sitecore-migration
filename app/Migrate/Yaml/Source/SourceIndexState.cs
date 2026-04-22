using ProtoBuf;
using System;

namespace Nevnet.Sitecore.Migration.Yaml.Source
{
    [ProtoContract]
    internal sealed class SourceIndexHeader
    {
        public const int CurrentSchemaVersion = 1;

        [ProtoMember(1)]
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        [ProtoMember(2)]
        public string DatabaseName { get; set; } = string.Empty;

        [ProtoMember(3)]
        public string CorpusRootPath { get; set; } = string.Empty;

        [ProtoMember(4)]
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    }

    [ProtoContract]
    internal sealed class SourceIndexRecord
    {
        [ProtoMember(1)]
        public Guid Id { get; set; }

        [ProtoMember(2)]
        public Guid ParentId { get; set; }

        [ProtoMember(3)]
        public Guid TemplateId { get; set; }

        [ProtoMember(4)]
        public string Name { get; set; } = string.Empty;

        [ProtoMember(5)]
        public string Path { get; set; } = string.Empty;

        [ProtoMember(6)]
        public string FilePath { get; set; } = string.Empty;
    }

    [ProtoContract]
    internal sealed class SourceIndexWorkflowState
    {
        [ProtoMember(1)]
        public Guid Id { get; set; }

        [ProtoMember(2)]
        public bool IsFinal { get; set; }
    }
}
