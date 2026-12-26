using System.Collections.Generic;

namespace Qwiq.Client.Soap
{
    public class WorkItemStoreConfiguration : Qwiq.WorkItemStoreConfiguration
    {
        internal WorkItemStoreConfiguration()
        {
            _workItemExpand = WorkItemExpand.All;
            _defaultFields = CoreFieldRefNames.All;
        }

        private IEnumerable<string>? _defaultFields;

        private WorkItemExpand _workItemExpand;

        /// <inheritdoc/>
        ///
        public override IEnumerable<string>? DefaultFields
        {
            get => _defaultFields;
            set => _defaultFields = value;
        }

        /// <inheritdoc/>
        ///
        public override WorkItemErrorPolicy WorkItemErrorPolicy { get; set; }

        /// <inheritdoc/>
        ///
        public override WorkItemExpand WorkItemExpand
        {
            get => _workItemExpand;
            set => _workItemExpand = value;
        }
    }
}