using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Instructions;

namespace Nevnet.Sitecore.Migration.Source
{
    public interface ISourceItem
    {
        ISourceRepository Repository { get; }
        IPathContext Context { get; }
        Guid Id { get; }
        Guid ParentId { get; }
        ISourceItem Parent { get; }
        Guid TemplateId { get; }
        string Name { get; }
        string Path { get; }
        string FilePath { get; }
        string Database { get; }

        Task<string> TemplateNameAsync(CancellationToken cancellationToken = default);
        Task<ISourceItem> ParentAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ISourceItem>> ChildrenAsync(CancellationToken cancellationToken = default);
        Task<FieldContainer> GetFieldsAsync(CancellationToken cancellationToken = default);
        Task<FieldContainer> GetFieldsAsync(string[] fieldNames = null, Dictionary<string, string> renameFields = null, bool includeStandardValues = false, CancellationToken cancellationToken = default);
        Task<string> GetFieldValueAsync(string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<Guid>> GetReferenceIdsAsync(string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default);
        Task<ISourceItem> GetReferenceAsync(string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default);
    }
}
