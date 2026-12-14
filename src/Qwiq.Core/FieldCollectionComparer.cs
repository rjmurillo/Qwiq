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

            for (var i = 0; i < x.Count; i++)
            {
                var field = x is FieldCollection live ? live.GetFieldForComparison(live.Definitions[i]) : x[i];
                var other = Find(y, field.Id);
                if (!GenericComparer<IField>.Default.Equals(field, other)) return false;
            }

            return true;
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

        private static IField? Find(IReadOnlyObjectWithIdCollection<IField, int> fields, int id)
        {
            if (fields is FieldCollection live)
            {
                return live.Definitions.TryGetById(id, out var definition) && definition != null
                    ? live.GetFieldForComparison(definition)
                    : null;
            }

            return fields.TryGetById(id, out var field) ? field : null;
        }

        // A SOAP call can compare the target with its own interface proxy.
        private static IReadOnlyObjectWithIdCollection<IField, int> Unwrap(IReadOnlyObjectWithIdCollection<IField, int> fields)
        {
            return ProxyUtil.GetUnproxiedInstance(fields) as IReadOnlyObjectWithIdCollection<IField, int> ?? fields;
        }
    }
}
