using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Should;

namespace Qwiq.Mocks
{
    [TestClass]
    public sealed class MockQueryByWiqlTests : IDisposable
    {
        private const string ParentLinks = "([System.Links.LinkType] = 'System.LinkTypes.Hierarchy-Reverse')";

        private MockWorkItemStore _store = null!;

        [TestInitialize]
        public void Initialize()
        {
            var type = new MockWorkItemType("Bug");
            _store = new MockWorkItemStore();
            _store.Add(CreateItem(type, 1, "One"), CreateItem(type, 2, "Two"), CreateItem(type, 3, "Three"));
            _store.AddChildLink(1, 2);
            _store.AddChildLink(1, 3);
        }

        public void Dispose()
        {
            _store?.Dispose();
        }

        [TestMethod]
        public void Link_query_returns_only_links_that_match_the_link_type()
        {
            Links($"SELECT * FROM WorkItemLinks WHERE {ParentLinks}").ShouldEqual("2-1,3-1");
        }

        [TestMethod]
        public void Link_query_returns_a_link_once_for_each_matching_link_predicate()
        {
            Links($"SELECT * FROM WorkItemLinks WHERE {ParentLinks} OR {ParentLinks}")
                .ShouldEqual("2-1,2-1,3-1,3-1");
        }

        [TestMethod]
        public void Link_query_applies_the_field_predicates()
        {
            Links($"SELECT * FROM WorkItemLinks WHERE {ParentLinks} AND ([Source].[System.Title] = 'Three')")
                .ShouldEqual("3-1");
        }

        [TestMethod]
        public void Link_query_returns_links_without_a_type()
        {
            var item = CreateItem(new MockWorkItemType("Bug"), 4, "Four");
            item.Links.Add(new MockRelatedLink(null, 4));
            _store.Add(item);

            Links($"SELECT * FROM WorkItemLinks WHERE {ParentLinks}").ShouldEqual("2-1,3-1,0-4");
        }

        [TestMethod]
        public void In_predicate_trims_each_value()
        {
            Links($"SELECT * FROM WorkItemLinks WHERE {ParentLinks} AND ([Source].[System.Title] IN ('Two' , 'Three'))")
                .ShouldEqual("2-1,3-1");
        }

        [TestMethod]
        public void Query_by_id_skips_missing_items_and_keeps_the_order()
        {
            var ids = new List<int> { 3, 99, 1 };

            var result = new MockQueryByWiqlFactory(_store).Create(ids).RunQuery();

            string.Join(",", result.Select(i => i.Id)).ShouldEqual("3,1");
        }

        private static MockWorkItem CreateItem(IWorkItemType type, int id, string title)
        {
            return new MockWorkItem(type, id) { Title = title };
        }

        private string Links(string wiql)
        {
            return string.Join(",", new MockQueryByWiql(wiql, _store).RunLinkQuery().Select(l => $"{l.SourceId}-{l.TargetId}"));
        }
    }

    [TestClass]
    public class MockWorkItemStoreTests
    {
        [TestMethod]
        public void Legacy_query_by_id_skips_missing_items_and_removes_duplicates()
        {
            var type = new MockWorkItemType("Bug");
            using var store = new MockWorkItemStore();
            store.Add(new MockWorkItem(type, 1), new MockWorkItem(type, 2));
            var ids = new List<int> { 2, 99, 0, 1, 2 };

            var result = new MockQuery(store, null, ids).RunQuery();

            string.Join(",", result.Select(i => i.Id)).ShouldEqual("2,1");
        }

        [TestMethod]
        public void Save_moves_the_work_item_type_to_the_store()
        {
            using var firstStore = new MockWorkItemStore();
            var type = new MockWorkItemType("Bug", store: firstStore);
            using var store = new MockWorkItemStore();

            store.Add(new MockWorkItem(type, 1));

            Assert.AreSame(store, type.Store);
        }

        [TestMethod]
        public void Save_adds_a_missing_type_to_the_project()
        {
            using var store = new MockWorkItemStore();

            store.Add(new MockWorkItem(new MockWorkItemType("Custom Type"), 1));

            store.Projects.Single().WorkItemTypes.Contains("Custom Type").ShouldBeTrue();
        }

        [TestMethod]
        public void Field_definitions_need_a_store()
        {
            IWorkItemStore? store = null;

            Assert.ThrowsException<ArgumentNullException>(() => new MockFieldDefinitionCollection(store!));
        }
    }

    [TestClass]
    public class MockWorkItemTests
    {
        [TestMethod]
        public void Copy_keeps_cloneable_fields_and_links_both_items()
        {
            using var store = new MockWorkItemStore();
            var item = new MockWorkItem(new MockWorkItemType("Bug"), 7) { Title = "Original" };
            store.Add(item);

            var copy = item.Copy();

            copy.Title.ShouldEqual("Original");
            copy.Id.ShouldEqual(0);
            copy.History.ShouldEqual("Copied from Work Item 7");
            copy.Links.OfType<IRelatedLink>().Single().RelatedWorkItemId.ShouldEqual(7);
            item.Links.OfType<IRelatedLink>().Single().RelatedWorkItemId.ShouldBeLessThan(0);
        }

        [TestMethod]
        public void New_items_get_different_temporary_ids()
        {
            using var store = new MockWorkItemStore();
            var item = new MockWorkItem(new MockWorkItemType("Bug"), 7);
            store.Add(item);

            item.Copy();
            item.Copy();

            item.Links.OfType<IRelatedLink>().Select(l => l.RelatedWorkItemId).Distinct().Count().ShouldEqual(2);
        }

        [TestMethod]
        public void Validate_returns_only_the_invalid_fields()
        {
            var valid = new MockField(MockFieldDefinition.Create("Valid"), "a");
            var invalid = new MockField(MockFieldDefinition.Create("Invalid"), "b", null, ValidationState.InvalidPath);

            new MockWorkItem("Bug", valid, invalid).Validate().Single().Name.ShouldEqual("Invalid");
        }

        [TestMethod]
        public void Validate_returns_an_empty_sequence_for_valid_fields()
        {
            var valid = new MockField(MockFieldDefinition.Create("Valid"), "a");

            new MockWorkItem("Bug", valid).Validate().Any().ShouldBeFalse();
        }

        [TestMethod]
        public void Field_revision_cannot_change()
        {
            var field = new MockField(MockFieldDefinition.Create("Custom"), "a");
            _ = new MockWorkItem("Bug", field);

            Assert.ThrowsException<InvalidOperationException>(() => new MockWorkItem("Bug", field));
        }
    }

    [TestClass]
    public class PropertyValueGeneratorTests
    {
        [TestMethod]
        public void PopulateInstance_sets_writable_properties_and_skips_the_named_ones()
        {
            var item = new MockWorkItem(new MockWorkItemType("Bug"), 5) { Description = "keep" };

            var skipped = new List<string> { "description" };

            var result = new PropertyValueGenerator<MockWorkItem>(skipped).PopulateInstance(item);

            Assert.AreSame(item, result);

            item.Id.ShouldEqual(5);
            item.Description.ShouldEqual("keep");
            string.IsNullOrEmpty(item.Title).ShouldBeFalse();
        }

        [TestMethod]
        public void GetRandomValue_returns_null_or_an_id_for_a_nullable_integer()
        {
            var generator = new PropertyValueGenerator<MockWorkItem>();
            var item = new MockWorkItem(new MockWorkItemType("Bug"), 5);

            var values = Enumerable.Range(0, 200).Select(_ => generator.GetRandomValue(item, "Any", typeof(int?))).ToList();

            values.ShouldContain(null);
            values.OfType<int>().Any().ShouldBeTrue();
            values.All(v => v == null || v is int).ShouldBeTrue();
        }

        [TestMethod]
        public void GetRandomValue_returns_an_object_for_an_unknown_type()
        {
            var item = new MockWorkItem(new MockWorkItemType("Bug"), 5);

            new PropertyValueGenerator<MockWorkItem>().GetRandomValue(item, "Any", typeof(Version))!.GetType().ShouldEqual(typeof(object));
        }
    }
}
