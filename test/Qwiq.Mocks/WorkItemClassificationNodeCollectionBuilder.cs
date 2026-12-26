using System;
using System.Collections.Generic;
using System.Text;

namespace Qwiq.Mocks
{
    internal static class WorkItemClassificationNodeCollectionBuilder
    {
        public static IWorkItemClassificationNodeCollection<int> Build(NodeType type)
        {
            return new WorkItemClassificationNodeCollection<int>(BuildNode(type));
        }

        private static IEnumerable<IWorkItemClassificationNode<int>> BuildNode(NodeType type)
        {
            var path = new StringBuilder("\\");
            for (int j = 1; j < 4; j++)
            {
                path.Append(j).Append('\\');
                yield return new WorkItemClassificationNode<int>(j, type, path.ToString(), new Uri("http://localhost/nodes/" + j));
            }
        }
    }
}