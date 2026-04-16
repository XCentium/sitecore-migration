using System;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Instructions;

namespace Nevnet.Sitecore.Migration.Source
{
    public sealed class SourceItem
    {
        private readonly ISourceRepository repository;
        private readonly IPathExecutionScope scope;

        internal SourceItem(
            ISourceRepository repository,
            IPathExecutionScope scope,
            Guid id,
            Guid parentId,
            Guid templateId,
            string name,
            string path,
            string filePath)
        {
            this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
            this.scope = scope ?? throw new ArgumentNullException(nameof(scope));
            Id = id;
            ParentId = parentId;
            TemplateId = templateId;
            Name = name ?? string.Empty;
            Path = path ?? string.Empty;
            FilePath = filePath ?? string.Empty;
        }

        internal ISourceRepository Repository => repository;
        internal IPathExecutionScope Scope => scope;

        public Guid Id { get; }
        public Guid ParentId { get; }
        public Guid TemplateId { get; }
        public string TemplateName => repository.GetTemplateName(TemplateId);
        public string Name { get; }
        public string Path { get; }
        public string FilePath { get; }
        public string Database => repository.DatabaseName;

        public SourceItem Parent => repository.GetById(ParentId, scope);
        public IEnumerable<SourceItem> Children => repository.GetChildren(Id, scope);
        public FieldContainer Fields => repository.GetFields(Id, scope);

        public FieldContainer GetFields(string[] fieldNames = null, Dictionary<string, string> renameFields = null, bool includeStandardValues = false)
        {
            return SourceItemExtensions.GetFields(this, fieldNames, renameFields, includeStandardValues);
        }

        public string GetFieldValue(string fieldName, int? version = null, string language = null)
        {
            return SourceItemExtensions.GetFieldValue(this, fieldName, version, language);
        }

        public IEnumerable<Guid> GetReferenceIds(string fieldName, int? version = null, string language = null)
        {
            return SourceItemExtensions.GetReferenceIds(this, fieldName, version, language);
        }

        public SourceItem GetReference(string fieldName, int? version = null, string language = null)
        {
            return SourceItemExtensions.GetReference(this, fieldName, version, language);
        }

        public override string ToString()
        {
            return Path;
        }
    }
}
