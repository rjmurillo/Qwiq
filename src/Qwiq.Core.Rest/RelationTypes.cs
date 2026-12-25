using System;
using System.Collections.Generic;
using System.Globalization;

namespace Qwiq.Client.Rest
{
    /// <summary>
    /// Names and attribute readers for the resource relations of a work item.
    /// </summary>
    internal static class RelationTypes
    {
        internal const string AttachedFile = "AttachedFile";
        internal const string ArtifactLink = "ArtifactLink";
        internal const string Hyperlink = "Hyperlink";

        internal const string CommentAttribute = "comment";
        internal const string NameAttribute = "name";

        internal static bool Is(string? rel, string relationType)
        {
            return string.Equals(rel, relationType, StringComparison.OrdinalIgnoreCase);
        }

        internal static string? GetString(IDictionary<string, object>? attributes, string name)
        {
            if (attributes == null || !attributes.TryGetValue(name, out var value)) return null;
            return value?.ToString();
        }

        internal static long GetInt64(IDictionary<string, object>? attributes, string name)
        {
            if (attributes == null || !attributes.TryGetValue(name, out var value) || value == null) return 0;
            return Convert.ToInt64(value, CultureInfo.InvariantCulture);
        }

        internal static DateTime GetUtcDateTime(IDictionary<string, object>? attributes, string name)
        {
            if (attributes == null || !attributes.TryGetValue(name, out var value) || value == null)
            {
                return DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);
            }

            return value is DateTime dateTime
                       ? dateTime.Kind == DateTimeKind.Local ? dateTime.ToUniversalTime() : DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)
                       : DateTime.Parse(
                           value.ToString()!,
                           CultureInfo.InvariantCulture,
                           DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
        }
    }
}
