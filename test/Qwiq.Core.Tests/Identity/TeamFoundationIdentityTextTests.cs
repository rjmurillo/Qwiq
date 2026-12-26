using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.VisualStudio.Services.Common;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace Qwiq.Identity
{
    [TestClass]
    public class TeamFoundationIdentityTextTests
    {
        private static readonly Guid Id = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");

        [DataTestMethod]
        [DataRow("DOMAIN", 0, @"DOMAIN\ann")]
        [DataRow("DOMAIN", 3, @"DOMAIN\ann:3")]
        [DataRow("", 0, "ann")]
        [DataRow("", 3, "ann:3")]
        public void UniqueName_depends_on_the_domain_and_the_unique_user_id(string domain, int uniqueUserId, string expected)
        {
            new StubIdentity(domain, uniqueUserId).UniqueName.ShouldBe(expected);
        }

        [TestMethod]
        public void ToString_writes_the_id_with_hyphens()
        {
            new StubIdentity("DOMAIN", 0).ToString().ShouldStartWith("Identity 0f8fad5b-d9cb-469f-a165-70867728950e (IdentityType: ");
        }

        [TestMethod]
        public void DeniedOrNotExistException_writes_the_project_id_with_hyphens()
        {
            new DeniedOrNotExistException(Id).Message.ShouldContain("The team project 0f8fad5b-d9cb-469f-a165-70867728950e does not exist.");
        }

        private sealed class StubIdentity : TeamFoundationIdentity
        {
            private readonly string _domain;

            public StubIdentity(string domain, int uniqueUserId)
                : base(true, Id, uniqueUserId)
            {
                _domain = domain;
            }

            public override IIdentityDescriptor Descriptor { get; } = new IdentityDescriptor("System.Security.Principal.WindowsIdentity", "S-1-1-0");

            public override string DisplayName => "Ann";

            public override string? GetAttribute(string name, string? defaultValue)
            {
                if (name == IdentityAttributeTags.Domain) return _domain;
                return name == IdentityAttributeTags.AccountName ? "ann" : defaultValue;
            }

            public override IEnumerable<KeyValuePair<string, object>> GetProperties() => Enumerable.Empty<KeyValuePair<string, object>>();

            public override object GetProperty(string name) => name;
        }
    }
}
