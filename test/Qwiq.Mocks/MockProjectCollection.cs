using System.Collections.Generic;


namespace Qwiq.Mocks
{
    internal class MockProjectCollection : ProjectCollection
    {
        public MockProjectCollection(IWorkItemStore store)
            : this(new MockProject(store))
        {
        }

        public MockProjectCollection(MockProject project)
            : this(new List<IProject> { project })
        {
        }

        public MockProjectCollection(List<IProject> projects)
            : base(projects)
        {
        }
    }
}