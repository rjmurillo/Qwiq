using System;
using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace Qwiq.WorkItemStore.WorkItem
{
    [TestClass]
    public class WorkItemCoreDefaultValueTests
    {
        private readonly StubWorkItem _item = new StubWorkItem();

        [TestMethod]
        public void A_missing_string_field_reads_as_an_empty_string()
        {
            _item.Read<string>("Custom.Missing").ShouldBe(string.Empty);
        }

        [TestMethod]
        public void A_missing_object_field_reads_as_null()
        {
            _item.Read<object>("Custom.Missing").ShouldBeNull();
        }

        [TestMethod]
        public void A_missing_nullable_field_reads_as_null()
        {
            _item.Read<int?>("Custom.Missing").ShouldBeNull();
        }

        [TestMethod]
        public void A_missing_value_type_field_reads_as_its_default()
        {
            _item.Read<int>("Custom.Missing").ShouldBe(0);
        }

        private sealed class StubWorkItem : WorkItemCore
        {
            public StubWorkItem()
                : base(new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase))
            {
            }

            public override string Url => string.Empty;

            public T Read<T>(string name) => GetValue<T>(name);
        }
    }
}
