using Microsoft.VisualStudio.TestTools.UnitTesting;

using Should;

namespace Qwiq.Mapper.Identity
{
    public abstract class SingleDisplayNameContextSpecification : DisplayNameToAliasConverterContextSpecification
    {
        protected internal string DisplayName { get; set; } = null!;

        /// <inheritdoc />
        [TestMethod]
        [TestCategory("localOnly")]
        [TestCategory("SOAP")]
        public virtual void Converted_value_contains_a_single_result()
        {
            var val = (string)ConvertedValue;
            val.ShouldNotBeNull();
        }

        /// <inheritdoc />
        public override void When()
        {
            ConvertedValue = TimedAction(() => ValueConverter.Map(DisplayName), "SOAP", "Map");
        }
    }
}