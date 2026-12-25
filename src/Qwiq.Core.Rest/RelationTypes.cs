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
        private const int NoEndYear = 9999;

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

        internal static DateTime GetLocalDateTime(IDictionary<string, object>? attributes, string name)
        {
            return ToLocal(GetUtcDateTime(attributes, name));
        }

        /// <summary>Converts a date from the server to local time, as the SOAP client does.</summary>
        /// <remarks>The first and the last date mean "no date", so they do not change.</remarks>
        internal static DateTime ToLocal(DateTime value)
        {
            return value == DateTime.MinValue || value.Year == NoEndYear ? value : value.ToLocalTime();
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
