using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.PropertyGrid.Controls;
using Avalonia.PropertyGrid.Utils;

namespace Avalonia.PropertyGrid.UnitTests.Model
{
    [TestClass]
    public class UnitTestViews
    {
        [TestMethod]
        public void Test_ViewType_EnumValues()
        {
            var values = Enum.GetValues<PropertyGridViewType>();
            Assert.AreEqual(2, values.Length);
            Assert.IsTrue(values.Contains(PropertyGridViewType.Tiled));
            Assert.IsTrue(values.Contains(PropertyGridViewType.Tree));
            Assert.AreEqual(2, PropertyGridEnumValuesHelper.PropertyGridViewTypeValues.Length);
        }

        [TestMethod]
        public void Test_IPropertyGrid_ViewApi()
        {
            Assert.IsNotNull(typeof(IPropertyGrid).GetProperty(nameof(IPropertyGrid.ViewType)));
            Assert.IsNotNull(typeof(IPropertyGrid).GetProperty(nameof(IPropertyGrid.View)));
            Assert.AreEqual(typeof(PropertyGridViewType), typeof(IPropertyGrid).GetProperty(nameof(IPropertyGrid.ViewType))!.PropertyType);
            Assert.AreEqual(typeof(IPropertyGridView), typeof(IPropertyGrid).GetProperty(nameof(IPropertyGrid.View))!.PropertyType);
        }

        [TestMethod]
        public void Test_CellInfoContainerIsViewIndependent()
        {
            var property = typeof(IPropertyGridCellInfo).GetProperty(nameof(IPropertyGridCellInfo.Container));
            Assert.IsNotNull(property);
            Assert.AreEqual(typeof(Control), property!.PropertyType);
            Assert.IsNotNull(typeof(IPropertyGridCellInfo).GetMethod(nameof(IPropertyGridCellInfo.UpdateHighlightedText)));
        }

        [TestMethod]
        public void Test_ViewImplementations()
        {
            Assert.IsTrue(typeof(IPropertyGridView).IsAssignableFrom(typeof(PropertyGridTreeView)));

            var adapter = typeof(Avalonia.PropertyGrid.Controls.PropertyGrid).Assembly.GetType("Avalonia.PropertyGrid.Controls.Implements.PropertyGridTiledViewAdapter");
            Assert.IsNotNull(adapter);
            Assert.IsTrue(typeof(IPropertyGridView).IsAssignableFrom(adapter));
        }
    }
}
