using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics.CodeAnalysis;
using Microsoft.VisualStudio.Services.Common;

namespace Qwiq
{
    /// <summary>
    /// Represents an identity descriptor for TFS/Azure DevOps identities.
    /// </summary>
    /// <remarks>
    /// CA1036 is suppressed because this class implements IComparable for use in sorted collections
    /// and dictionary keys, but comparison operators (&lt;, &gt;, &lt;=, &gt;=) are not used anywhere
    /// in the codebase. Adding unused operators would increase API surface without benefit.
    /// </remarks>
    [SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Comparison operators are not used in this codebase; IComparable is implemented for sorting/dictionary key purposes only.")]
    public class IdentityDescriptor : IIdentityDescriptor, IComparable<IdentityDescriptor>, IEquatable<IdentityDescriptor>
    {
        // The SDK removed IdentityTypeMapper after 15.112.1. These IDs determine
        // descriptor ordering, equality and the value exposed to derived classes.
        private static readonly Dictionary<byte, string> TypeNames = new Dictionary<byte, string>
        {
            [3] = "System.Security.Principal.WindowsIdentity",
            [4] = "Microsoft.TeamFoundation.Identity",
            [5] = "Microsoft.IdentityModel.Claims.ClaimsIdentity",
            [6] = "Microsoft.TeamFoundation.BindPendingIdentity",
            [7] = "Microsoft.TeamFoundation.UnauthenticatedIdentity",
            [8] = "Microsoft.TeamFoundation.ServiceIdentity",
            [9] = "Microsoft.TeamFoundation.AggregateIdentity",
            [10] = "Microsoft.TeamFoundation.ImportedIdentity",
            [100] = "Microsoft.VisualStudio.Services.Identity.ServerTestIdentity",
            [252] = "System:Scope",
            [253] = "System:License",
            [254] = "System:ServicePrincipal",
            [255] = "Microsoft.VisualStudio.Services.Identity.UnknownIdentity",
        };

        private static readonly Dictionary<string, byte> TypeIds =
            TypeNames.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);

        private string _identifier = null!;

        /// <summary>
        /// </summary>
        /// <param name="identityType"></param>
        /// <param name="identifier"></param>
        /// <example>
        ///     User:
        ///     "Microsoft.IdentityModel.Claims.ClaimsIdentity", "2fa3a376-370f-4226-9fbb-d778e4b5bf74\\ftotten@fabrikam.com"
        ///     Service:
        ///     "Microsoft.TeamFoundation.ServiceIdentity",
        ///     "d9454f90-6587-4699-9357-3e83e331580a:Build:f2200ea9-52cf-4343-8c80-af2cfa409984"
        ///     TFS Identity:
        ///     "Microsoft.TeamFoundation.Identity",
        ///     "S-1-9-1234567890-1234567890-123456789-1234567890-1234567890-1-1234567890-1234567890-1234567890-1234567890"
        /// </example>
        public IdentityDescriptor(string identityType, string identifier)
        {
            IdentityType = identityType;
            Identifier = identifier;
        }

        public string Identifier
        {
            get => _identifier;
            private set
            {
                if (string.IsNullOrEmpty(value)) throw new ArgumentNullException(nameof(value));
                if (value.Length > IdentityConstants.MaxIdLength) throw new ArgumentOutOfRangeException(nameof(value));
                _identifier = value;
            }
        }

        public string IdentityType
        {
            get => TypeNames[IdentityTypeId];
            private set
            {
                if (string.IsNullOrEmpty(value)) throw new ArgumentNullException(nameof(value));
                if (value.Length > IdentityConstants.MaxTypeLength) throw new ArgumentOutOfRangeException(nameof(value));
                IdentityTypeId = TypeIds.TryGetValue(value, out var id) ? id : byte.MaxValue;
            }
        }

        protected internal byte IdentityTypeId { get; private set; }

        public int CompareTo(IdentityDescriptor? other)
        {
            if (this == other) return 0;
            if (this == null && other != null) return -1;
            if (this != null && other == null) return 1;

            var num = 0;
            if (IdentityTypeId > other!.IdentityTypeId) num = 1;
            else if (IdentityTypeId < other!.IdentityTypeId) num = -1;

            if (num == 0) num = StringComparer.OrdinalIgnoreCase.Compare(Identifier, other!.Identifier);
            return num;
        }

        public override int GetHashCode()
        {
            return IdentityTypeId ^ StringComparer.OrdinalIgnoreCase.GetHashCode(Identifier);
        }

        /// <inheritdoc />
        public bool Equals(IdentityDescriptor? other)
        {
            return CompareTo(other) == 0;
        }

        /// <inheritdoc />
        public override bool Equals(object? obj)
        {
            return Equals(obj as IdentityDescriptor);
        }

        public override string ToString()
        {
            return IdentityType + ";" + _identifier;
        }

    }
}