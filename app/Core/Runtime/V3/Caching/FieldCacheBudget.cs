using System;
using System.Collections.Generic;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Caching
{
    internal sealed class FieldCacheBudget
    {
        private readonly object gate = new object();
        private readonly long? limitBytes;
        private readonly LinkedList<FieldCacheLease> recency = new LinkedList<FieldCacheLease>();
        private long retainedBytes;

        internal FieldCacheBudget(long? limitBytes)
        {
            if (limitBytes.HasValue && limitBytes.Value < 0)
                throw new ArgumentOutOfRangeException(nameof(limitBytes));
            this.limitBytes = limitBytes;
        }

        internal bool IsOversized(long weight) => limitBytes.HasValue && weight > limitBytes.Value;
        internal long? LimitBytes => limitBytes;

        internal IReadOnlyList<FieldCacheLease> Register(
            RepositoryFieldCache owner,
            Guid itemId,
            long weight,
            out FieldCacheLease lease)
        {
            lease = null;
            if (!limitBytes.HasValue)
                return Array.Empty<FieldCacheLease>();

            var evicted = new List<FieldCacheLease>();
            lock (gate)
            {
                lease = new FieldCacheLease(owner, itemId, weight);
                lease.Node = recency.AddFirst(lease);
                lease.Active = true;
                retainedBytes += weight;

                while (retainedBytes > limitBytes.Value && recency.Last != null)
                {
                    var victim = recency.Last.Value;
                    recency.RemoveLast();
                    victim.Node = null;
                    victim.Active = false;
                    retainedBytes -= victim.Weight;
                    evicted.Add(victim);
                }
            }

            return evicted;
        }

        internal bool IsActive(FieldCacheLease lease)
        {
            if (lease == null)
                return true;
            lock (gate)
                return lease.Active;
        }

        internal void Touch(FieldCacheLease lease)
        {
            if (lease == null)
                return;

            lock (gate)
            {
                if (!lease.Active || lease.Node == null)
                    return;
                recency.Remove(lease.Node);
                recency.AddFirst(lease.Node);
            }
        }

        internal void Remove(FieldCacheLease lease)
        {
            if (lease == null)
                return;

            lock (gate)
            {
                if (!lease.Active)
                    return;
                lease.Active = false;
                retainedBytes -= lease.Weight;
                if (lease.Node != null)
                    recency.Remove(lease.Node);
                lease.Node = null;
            }
        }
    }

    internal sealed class FieldCacheLease
    {
        internal FieldCacheLease(RepositoryFieldCache owner, Guid itemId, long weight)
        {
            Owner = owner;
            ItemId = itemId;
            Weight = weight;
        }

        internal RepositoryFieldCache Owner { get; }
        internal Guid ItemId { get; }
        internal long Weight { get; }
        internal bool Active { get; set; }
        internal LinkedListNode<FieldCacheLease> Node { get; set; }
    }
}
