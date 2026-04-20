using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Instructions;
using Nevnet.Sitecore.Migration.Source;

namespace Nevnet.Sitecore.Migration.Yaml.Source
{
    internal sealed class SourceItem : ISourceItem
    {
        private readonly ISourceRepository repository;
        private readonly IPathContext context;

        internal SourceItem(
            ISourceRepository repository,
            IPathContext context,
            Guid id,
            Guid parentId,
            Guid templateId,
            string name,
            string path,
            string filePath)
        {
            this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            Id = id;
            ParentId = parentId;
            TemplateId = templateId;
            Name = name ?? string.Empty;
            Path = path ?? string.Empty;
            FilePath = filePath ?? string.Empty;
        }

        public ISourceRepository Repository => repository;
        public IPathContext Context => context;
        public Guid Id { get; }
        public Guid ParentId { get; }
        public Guid TemplateId { get; }
        public string Name { get; }
        public string Path { get; }
        public string FilePath { get; }
        public string Database => repository.DatabaseName;

        public Task<string> TemplateNameAsync(CancellationToken cancellationToken = default)
        {
            return repository.GetTemplateNameAsync(TemplateId, cancellationToken);
        }

        public Task<ISourceItem> ParentAsync(CancellationToken cancellationToken = default)
        {
            return repository.GetByIdAsync(ParentId, context, cancellationToken);
        }

        public Task<IReadOnlyList<ISourceItem>> ChildrenAsync(CancellationToken cancellationToken = default)
        {
            return repository.GetChildrenAsync(Id, context, cancellationToken);
        }

        public Task<FieldContainer> GetFieldsAsync(CancellationToken cancellationToken = default)
        {
            return repository.GetFieldsAsync(Id, context, cancellationToken);
        }

        public Task<FieldContainer> GetFieldsAsync(string[] fieldNames = null, Dictionary<string, string> renameFields = null, bool includeStandardValues = false, CancellationToken cancellationToken = default)
        {
            return SourceItemExtensions.GetFieldsAsync(this, fieldNames, renameFields, includeStandardValues, cancellationToken);
        }

        public Task<string> GetFieldValueAsync(string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default)
        {
            return SourceItemExtensions.GetFieldValueAsync(this, fieldName, version, language, cancellationToken);
        }

        public Task<IReadOnlyList<Guid>> GetReferenceIdsAsync(string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default)
        {
            return SourceItemExtensions.GetReferenceIdsAsync(this, fieldName, version, language, cancellationToken);
        }

        public Task<ISourceItem> GetReferenceAsync(string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default)
        {
            return SourceItemExtensions.GetReferenceAsync(this, fieldName, version, language, cancellationToken);
        }

        public override string ToString()
        {
            return Path;
        }
    }
}
