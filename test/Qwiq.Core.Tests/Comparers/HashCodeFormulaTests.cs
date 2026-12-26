using System;
using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Qwiq.Mocks;
using Shouldly;

namespace Qwiq.Comparers
{
    /// <summary>
    /// Pins the exact hash codes, because an equality test between two instances does not notice a changed formula.
    /// </summary>
    [TestClass]
    public class HashCodeFormulaTests
    {
        [TestMethod]
        public void IdentifiableComparer_combines_the_seed_and_the_id()
        {
            IdentifiableComparer.Default.GetHashCode(new Identifiable(42)).ShouldBe(351 ^ 42);
        }

        [TestMethod]
        public void RelatedLink_combines_the_id_and_the_missing_link_type()
        {
            new RelatedLink(42).GetHashCode().ShouldBe(13 * ((13 * 27) ^ 42));
        }

        [TestMethod]
        public void WorkItemLinkInfoComparer_combines_the_source_and_the_target()
        {
            var link = new WorkItemLinkInfo(7, 9, new Lazy<IWorkItemLinkTypeEnd?>(() => null));

            WorkItemLinkInfoComparer.Default.GetHashCode(link).ShouldBe((13 * ((13 * 27) ^ 7)) ^ 9);
        }

        [TestMethod]
        public void WorkItemCollectionComparer_combines_the_items_in_id_order()
        {
            var type = new MockWorkItemType("Bug");
            var first = new MockWorkItem(type, 1);
            var second = new MockWorkItem(type, 2);
            var expected = (13 * ((13 * 27) ^ first.GetHashCode())) ^ second.GetHashCode();

            WorkItemCollectionComparer.Default
                                      .GetHashCode(new WorkItemCollection(new List<IWorkItem> { second, first }))
                                      .ShouldBe(expected);
        }

        [TestMethod]
        public void FieldDefinitionCollectionComparer_combines_the_definitions_in_name_order()
        {
            var first = new FieldDefinition(1, "Custom.A", "A");
            var second = new FieldDefinition(2, "Custom.B", "B");
            var expected = (13 * ((13 * 27) ^ first.GetHashCode())) ^ second.GetHashCode();

            FieldDefinitionCollectionComparer.Default
                                             .GetHashCode(new StubFieldDefinitionCollection(new List<IFieldDefinition> { second, first }))
                                             .ShouldBe(expected);
        }

        private sealed class StubFieldDefinitionCollection : FieldDefinitionCollection
        {
            public StubFieldDefinitionCollection(List<IFieldDefinition> definitions)
                : base(definitions)
            {
            }
        }

        private sealed class Identifiable : IIdentifiable<int>
        {
            public Identifiable(int id)
            {
                Id = id;
            }

            public int Id { get; }
        }
    }
}
