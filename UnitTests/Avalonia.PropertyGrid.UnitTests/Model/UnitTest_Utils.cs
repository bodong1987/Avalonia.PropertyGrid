using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Avalonia.PropertyGrid.Controls;
using Avalonia.PropertyGrid.Utils;
using PropertyModels.ComponentModel;
using PropertyModels.ComponentModel.DataAnnotations;
using PropertyModels.Extensions;
using PropertyModels.Utils;

namespace Avalonia.PropertyGrid.UnitTests.Model
{
    [TestClass]
    public class UnitTestUtils
    {
        [TestMethod]
        public void Test_PropertyDescriptorBuilder()
        {
            var builder1 = new PropertyDescriptorBuilder(new TestObject());

            var properties = builder1.GetProperties();

            Assert.IsNotNull(properties);
            Assert.AreEqual(2, properties.Count);

            var builder2 = new PropertyDescriptorBuilder(new TestObject[] { new() { ivalue = 100, str = "str0" }, new() { ivalue = 20, str = "str1" } });
            var properties2 = builder2.GetProperties();

            Assert.IsNotNull(properties2);
            Assert.AreEqual(2, properties2.Count);
        }

        [TestMethod]
        public void Test_EnumUtils()
        {
            var enums = EnumUtils.GetEnumValues<EnumPlatform>();

            Assert.IsNotNull(enums);
            Assert.AreEqual(2, enums.Length);
        }

        [TestMethod]
        public void Test_EnumValueWrapper_DisplayName()
        {
            var wrapper1 = new EnumValueWrapper(EnumPlatform.Windows);
            Assert.AreEqual("Microsoft.Windows", wrapper1.DisplayName);

            var wrapper2 = new EnumValueWrapper(EnumPlatform.MacOS);
            Assert.AreEqual("Apple.MacOS", wrapper2.DisplayName);
        }

        [TestMethod]
        public void Test_EnumValueWrapper_UndefinedValue()
        {
            // Create an enum value that is not defined in EnumPlatform
            const EnumPlatform undefinedValue = (EnumPlatform)999;
            var wrapper = new EnumValueWrapper(undefinedValue);

            // The display name should fall back to the value's ToString()
            Assert.AreEqual("999", wrapper.DisplayName);
        }

        [TestMethod]
        public void Test_EnumUtils_ExcludeAttribute()
        {
            var enums = EnumUtils.GetEnumValues<EnumPlatformWithExclude>();

            Assert.IsNotNull(enums);
            Assert.AreEqual(3, enums.Length); // Only one should be included
            Assert.AreEqual("Linux", enums[2].DisplayName);
        }

        [TestMethod]
        public void Test_GetUniqueFlagsExcluding()
        {
            const EnumFlags flags = EnumFlags.OptionA | EnumFlags.OptionB | EnumFlags.OptionC;
            var uniqueFlags = flags.GetUniqueFlagsExcluding().ToArray();

            Assert.IsNotNull(uniqueFlags);
            Assert.AreEqual(2, uniqueFlags.Length); // OptionB should be excluded
            Assert.IsTrue(uniqueFlags.Contains(EnumFlags.OptionA));
            Assert.IsTrue(uniqueFlags.Contains(EnumFlags.OptionC));
        }

        [TestMethod]
        public void Test_EnumPermitValuesAttribute()
        {
            _ = new TestObjectWithAttributes();
            var permitField = typeof(TestObjectWithAttributes).GetField("PermittedField");
            var permitAttribute = permitField.GetCustomAttribute<EnumPermitValuesAttribute<EnumPlatform>>();

            Assert.IsNotNull(permitAttribute);
            Assert.IsTrue(permitAttribute.AllowValue("Windows", EnumPlatform.Windows));
            Assert.IsFalse(permitAttribute.AllowValue("MacOS", EnumPlatform.MacOS));
        }

        [TestMethod]
        public void Test_EnumProhibitValuesAttribute()
        {
            _ = new TestObjectWithAttributes();
            var prohibitField = typeof(TestObjectWithAttributes).GetField("ProhibitedField");
            var prohibitAttribute = prohibitField.GetCustomAttribute<EnumProhibitValuesAttribute<EnumPlatform>>();

            Assert.IsNotNull(prohibitAttribute);
            Assert.IsFalse(prohibitAttribute.AllowValue("Windows", EnumPlatform.Windows));
            Assert.IsTrue(prohibitAttribute.AllowValue("MacOS", EnumPlatform.MacOS));
        }

        [TestMethod]
        public void Test_ValidatorUtils_ContextAttributeWithNullValue()
        {
            var target = new ContextValidationObject();
            var pd = TypeDescriptor.GetProperties(target)[nameof(ContextValidationObject.Name)]!;

            Assert.IsFalse(ValidatorUtils.TryValidateProperty(target, pd, out var message));
            Assert.AreEqual("Value is required", message);

            target.Name = "ok";
            Assert.IsTrue(ValidatorUtils.TryValidateProperty(target, pd, out message));
            Assert.AreEqual(string.Empty, message);
        }

        [TestMethod]
        public void Test_ValidatorUtils_ThrowingAttributeDoesNotCrash()
        {
            var target = new ContextValidationObject();
            var pd = TypeDescriptor.GetProperties(target)[nameof(ContextValidationObject.Broken)]!;

            Assert.IsFalse(ValidatorUtils.TryValidateProperty(target, pd, out var message));
            StringAssert.Contains(message, "boom");

            target.Name = "ok";
            Assert.IsFalse(ValidatorUtils.TryValidateObject(target, out message));
            StringAssert.Contains(message, "boom");
        }

        [TestMethod]
        public void Test_CellEditFactoryAttribute()
        {
            var props = TypeDescriptor.GetProperties(new CellEditFactoryObject());
            Assert.AreEqual(typeof(DummyFactoryA), props["A"]!.GetCustomAttribute<CellEditFactoryAttribute>()!.FactoryType);
            Assert.AreEqual(typeof(DummyFactoryB), props["B"]!.GetCustomAttribute<CellEditFactoryAttribute>()!.FactoryType);
            Assert.IsNull(props["Plain"]!.GetCustomAttribute<CellEditFactoryAttribute>());
        }

        [TestMethod]
        public void Test_ListElementDataDesc_DisposeUnsubscribes()
        {
            var list = new BindingList<double> { 1, 2 };
            var pd = new ListElementPropertyDescriptor("0", 0, typeof(double));
            var command = ReactiveCommand.Create(() => { });
            var model = new ListViewModel(command, command);
            var desc = new ListElementDataDesc(model, list, pd, null, command, command);

            var fired = 0;
            desc.ValueChanged += (_, _) => fired++;
            list[0] = 10;
            Assert.AreEqual(1, fired);

            desc.Dispose();
            list[0] = 20;
            Assert.AreEqual(1, fired);
            model.Dispose();
        }

        private sealed class DummyFactoryA;
        private sealed class DummyFactoryB;

        private sealed class CellEditFactoryObject
        {
            [CellEditFactory(typeof(DummyFactoryA))]
            public string A { get; set; }

            [CellEditFactory(typeof(DummyFactoryB))]
            public string B { get; set; }

            public string Plain { get; set; }
        }

        private sealed class ContextRequiredAttribute : ValidationAttribute
        {
            protected override ValidationResult IsValid(object value, ValidationContext validationContext)
            {
                Assert.IsNotNull(validationContext.MemberName);
                return value == null ? new ValidationResult("Value is required") : ValidationResult.Success;
            }
        }

        private sealed class ThrowingValidationAttribute : ValidationAttribute
        {
            protected override ValidationResult IsValid(object value, ValidationContext validationContext) =>
                throw new InvalidOperationException("boom");
        }

        private sealed class ContextValidationObject
        {
            [ContextRequired]
            public string Name { get; set; }

            [ThrowingValidation]
            public string Broken { get; set; }
        }
    }

    public enum EnumPlatform
    {
        [EnumDisplayName("Microsoft.Windows")]
        Windows,

        [EnumDisplayName("Apple.MacOS")]
        MacOS
    }

    public class TestObject
    {
        public string str { get; set; }
        // ReSharper disable once IdentifierTypo
        public int ivalue { get; set; }
    }

    public enum EnumPlatformWithExclude
    {
        [EnumDisplayName("Microsoft.Windows")]
        Windows,

        [EnumDisplayName("Apple.MacOS")]
        MacOS,

        [EnumDisplayName("Linux")]
        Linux,

        [EnumExclude]
        [EnumDisplayName("Excluded.Platform")]
        ExcludedPlatform
    }

    [Flags]
    public enum EnumFlags
    {
        OptionA = 1,
        [EnumExclude]
        OptionB = 2,
        OptionC = 4
    }

    public class TestObjectWithAttributes
    {
        [EnumPermitValues<EnumPlatform>(EnumPlatform.Windows)]
        public EnumPlatform PermittedField;

        [EnumProhibitValues<EnumPlatform>(EnumPlatform.Windows)]
        public EnumPlatform ProhibitedField;
    }
}