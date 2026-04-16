using System;
using Nevnet.Sitecore.Migration.Instructions;

namespace Nevnet.Sitecore.Migration.Source
{
    public interface IPathExecutionScope : IDisposable
    {
        FieldContainer GetOrAddFields(Guid id, Func<FieldContainer> loader);
    }
}
