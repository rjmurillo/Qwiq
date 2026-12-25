using System;
using System.Collections.Generic;
using System.IO;

using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;

namespace Qwiq.Client.Rest
{
    internal class Attachment : IAttachment
    {
        private const int MaximumCommentLength = 255;

        private readonly Action? _changed;
        private readonly bool _isReadOnly;
        private readonly WorkItemRelation _relation;
        private readonly string _originalComment;
        private string _comment;

        /// <param name="relation">The relation that describes the attached file.</param>
        /// <param name="index">The position of the relation on the server, or -1 when it is not saved.</param>
        /// <param name="changed">The action to run when the comment changes. An attachment without one is read-only.</param>
        internal Attachment(WorkItemRelation relation, int index, Action? changed)
        {
            _relation = relation ?? throw new ArgumentNullException(nameof(relation));
            Index = index;
            _changed = changed;
            _isReadOnly = changed == null;
            _originalComment = RelationTypes.GetString(relation.Attributes, RelationTypes.CommentAttribute) ?? string.Empty;
            _comment = _originalComment;
        }

        public DateTime AttachedTime => RelationTypes.GetLocalDateTime(_relation.Attributes, "authorizedDate");

        public string Comment
        {
            get => _comment;
            set
            {
                if (_isReadOnly) throw new InvalidOperationException("The history of a work item cannot be changed.");

                var comment = value ?? string.Empty;
                if (comment.Length > MaximumCommentLength)
                {
                    throw new ArgumentException($"An attachment comment cannot be longer than {MaximumCommentLength} characters.", nameof(value));
                }

                _comment = comment;
                _changed!();
            }
        }

        public DateTime CreationTime => RelationTypes.GetLocalDateTime(_relation.Attributes, "resourceCreatedDate");

        public string Extension => Path.GetExtension(Name);

        public bool IsSaved => Index >= 0;

        public DateTime LastWriteTime => RelationTypes.GetLocalDateTime(_relation.Attributes, "resourceModifiedDate");

        public long Length => RelationTypes.GetInt64(_relation.Attributes, "resourceSize");

        public string Name => RelationTypes.GetString(_relation.Attributes, RelationTypes.NameAttribute) ?? string.Empty;

        public Uri Uri => new Uri(_relation.Url, UriKind.Absolute);

        internal int Index { get; }

        internal bool IsCommentDirty => !string.Equals(_comment, _originalComment, StringComparison.Ordinal);

        internal void RestoreComment(string comment) => _comment = comment;

        /// <summary>Creates a relation that attaches the same file to another work item.</summary>
        internal WorkItemRelation ToNewRelation()
        {
            return new WorkItemRelation
            {
                Rel = RelationTypes.AttachedFile,
                Url = _relation.Url,
                Attributes = new Dictionary<string, object>
                {
                    [RelationTypes.NameAttribute] = Name,
                    [RelationTypes.CommentAttribute] = Comment
                }
            };
        }
    }
}
