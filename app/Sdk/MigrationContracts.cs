using System;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Sdk.Instructions;

namespace Nevnet.Sitecore.Migration.Sdk
{
    public interface IMigrationJob
    {
        IRepositoryCollection Repositories { get; }
        IInstructionSink Instructions { get; }
        IOwnedInstructionSink CreateInstructionFile(string name);
    }

    public interface IRepositoryCollection : IReadOnlyCollection<IItemRepository>
    {
        IItemRepository Get(string alias);
        IItemRepository GetOrDefault(string alias);
    }

    public interface IInstructionSink
    {
        void Add(IInstruction instruction);
        void AddRange(IEnumerable<IInstruction> instructions);
    }

    public interface IOwnedInstructionSink : IInstructionSink, IAsyncDisposable
    {
    }
}
