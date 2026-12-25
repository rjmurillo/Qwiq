using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;

namespace Qwiq.Client.Rest
{
    internal class WorkItemType : Qwiq.WorkItemType
    {
        private readonly Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItemType _type;
        private IFieldDefinitionCollection? _fdc;
        private HashSet<string>? _requiredFields;

        internal WorkItemType(
            Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItemType type,
            WorkItemStore store,
            string projectName)
            : base(
                type.Name,
                type.Description,
                null!)
        {
            Contract.Requires(type != null);

            _type = type ?? throw new ArgumentNullException(nameof(type));
            ArgumentNullException.ThrowIfNull(store);
            ProjectName = projectName ?? throw new ArgumentNullException(nameof(projectName));

            WorkItemFactory = () =>
            {
                var item = store.CreateWorkItem(this, ProjectName);
                return store.Configuration.ProxyCreationEnabled ? item.AsProxy() : item;
            };
        }

        /// <inheritdoc />
        public override IFieldDefinitionCollection FieldDefinitions => _fdc ?? (_fdc = new FieldDefinitionCollection(_type.Fields));

        internal string ProjectName { get; }

        /// <summary>Returns a value that indicates if the field must have a value in every state.</summary>
        internal bool IsRequired(string referenceName)
        {
            _requiredFields ??= new HashSet<string>(
                _type.Fields.Where(f => f.AlwaysRequired).Select(f => f.ReferenceName),
                StringComparer.OrdinalIgnoreCase);
            return _requiredFields.Contains(referenceName);
        }

        [ContractInvariantMethod]
        private void ObjectInvariant()
        {
            Contract.Invariant(_type != null);
        }
    }
}
