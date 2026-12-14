using System.Collections.Generic;
using Castle.DynamicProxy;

namespace Qwiq
{
    internal sealed class FieldCollectionComparer : IEqualityComparer<IReadOnlyObjectWithIdCollection<IField, int>>
    {
        public bool Equals(IReadOnlyObjectWithIdCollection<IField, int>? x, IReadOnlyObjectWithIdCollection<IField, int>? y)
        {
            if (ReferenceEquals(x, y)) return true;
            if (x == null || y == null) return false;

            // A SOAP call can compare the target with its own interface proxy.
            if (ReferenceEquals(ProxyUtil.GetUnproxiedInstance(x), ProxyUtil.GetUnproxiedInstance(y))) return true;
            if (x.Count != y.Count) return false;

            // Enumeration exposes only cached fields. Indexing covers all definitions.
            for (var i = 0; i < x.Count; i++)
            {
                var field = x[i];
                if (!y.TryGetById(field.Id, out var other) || !GenericComparer<IField>.Default.Equals(field, other))
                {
                    return false;
                }
            }

            return true;
        }

        public int GetHashCode(IReadOnlyObjectWithIdCollection<IField, int> obj)
        {
            if (obj == null) return 0;

            // SOAP can create a new field proxy for every lookup. IDs are stable across lookups and order.
            var hash = obj.Count;
            for (var i = 0; i < obj.Count; i++)
            {
                hash ^= obj[i].Id;
            }

            return hash;
        }
    }
}
