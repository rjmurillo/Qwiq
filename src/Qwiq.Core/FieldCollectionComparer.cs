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

            x = Unwrap(x);
            y = Unwrap(y);
            if (ReferenceEquals(x, y)) return true;
            if (x.Count != y.Count) return false;

            // Snapshot lookup keys can differ from the field IDs. Match actual IDs on both sides.
            var remaining = new Dictionary<int, IField>(x.Count);
            for (var i = 0; i < x.Count; i++)
            {
                var field = GetField(x, i);
                if (remaining.ContainsKey(field.Id)) return false;
                remaining.Add(field.Id, field);
            }

            for (var i = 0; i < y.Count; i++)
            {
                var field = GetField(y, i);
                if (!remaining.TryGetValue(field.Id, out var other) ||
                    !GenericComparer<IField>.Default.Equals(other, field)) return false;

                remaining.Remove(field.Id);
            }

            return remaining.Count == 0;
        }

        public int GetHashCode(IReadOnlyObjectWithIdCollection<IField, int> obj)
        {
            if (obj == null) return 0;

            // Field IDs are stable across lookup order and fresh SOAP wrappers.
            obj = Unwrap(obj);
            var hash = obj.Count;
            for (var i = 0; i < obj.Count; i++)
            {
                hash ^= obj is FieldCollection live ? live.Definitions[i].Id : obj[i].Id;
            }

            return hash;
        }

        private static IField GetField(IReadOnlyObjectWithIdCollection<IField, int> fields, int index)
        {
            return fields is FieldCollection live
                ? live.GetFieldForComparison(live.Definitions[index])
                : fields[index];
        }

        // A SOAP call can compare the target with its own interface proxy.
        private static IReadOnlyObjectWithIdCollection<IField, int> Unwrap(IReadOnlyObjectWithIdCollection<IField, int> fields)
        {
            return ProxyUtil.GetUnproxiedInstance(fields) as IReadOnlyObjectWithIdCollection<IField, int> ?? fields;
        }
    }
}
