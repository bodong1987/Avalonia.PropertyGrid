using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.Serialization;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.PropertyGrid.Controls.Implements;
using Avalonia.PropertyGrid.Localization;
using Avalonia.PropertyGrid.Services;
using Avalonia.PropertyGrid.Utils;
using Avalonia.PropertyGrid.ViewModels;
using PropertyModels.ComponentModel;
using PropertyModels.ComponentModel.DataAnnotations;
using PropertyModels.Extensions;
using PropertyModels.Utils;

namespace Avalonia.PropertyGrid.Controls;

/// <summary>
/// Classic tree view of a property grid: category rows are root nodes and expandable
/// objects become child rows instead of nested property grids.
/// </summary>
public partial class PropertyGridTreeView : UserControl, IPropertyGridView
{
    private readonly PropertyGridExpandableCache _expandableObjectCache = new();
    private readonly PropertyGridCellInfoCache _cellInfoCache = new();
    private readonly List<TreeViewItem> _categoryItems = [];
    private readonly List<Grid> _rowGrids = [];
    private double _nameWidth = 200;

    /// <summary>
    /// Gets or sets the grid that owns this view.
    /// </summary>
    public PropertyGrid Owner { get; set; } = null!;

    /// <inheritdoc />
    public PropertyGridViewType ViewType => PropertyGridViewType.Tree;

    /// <inheritdoc />
    public bool IsTitleVisible { get; set; } = true;

    /// <inheritdoc />
    public double NameWidth
    {
        get => _nameWidth;
        set
        {
            _nameWidth = value;
            SyncNameWidth();
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PropertyGridTreeView"/> class.
    /// </summary>
    public PropertyGridTreeView() => InitializeComponent();

    /// <inheritdoc />
    public void Refresh() => BuildPropertiesView();

    /// <inheritdoc />
    public void RefreshVisibilities(string? filterText) =>
        Owner.FilterCells(Owner.ViewModel, FilterCategory.Default, filterText);

    /// <inheritdoc />
    public void RefreshReadOnlyState(bool isReadOnly) =>
        ChangeReadonlyStateRecursively(_cellInfoCache, isReadOnly);

    /// <inheritdoc />
    public void OnEnterState() => IsVisible = true;

    /// <inheritdoc />
    public void OnLeaveState() => IsVisible = false;

    /// <inheritdoc />
    public IExpandableObjectCache GetExpandableObjectCache() => _expandableObjectCache;

    /// <inheritdoc />
    public IPropertyGridCellInfoCache GetCellInfoCache() => _cellInfoCache;

    /// <inheritdoc />
    public void ExpandAllCategories() => _categoryItems.ForEach(x => x.IsExpanded = true);

    /// <inheritdoc />
    public void CollapseAllCategories() => _categoryItems.ForEach(x => x.IsExpanded = false);

    private void BuildPropertiesView()
    {
        PropertiesTree.Items.Clear();
        _categoryItems.Clear();
        ClearPropertyChangedObservers(_cellInfoCache.Children);
        _cellInfoCache.Clear();
        _expandableObjectCache.Clear();
        _rowGrids.Clear();

        var target = Owner.ViewModel.Context;
        if (target == null)
        {
            return;
        }

        _expandableObjectCache.Add(target);
        var referencePath = new ReferencePath();
        referencePath.BeginScope(target.GetType().Name);

        try
        {
            if (Owner.IsCategoryVisible)
            {
                BuildCategoryRows(target, referencePath);
            }
            else
            {
                var properties = GetOrderedRootProperties(target);
                foreach (var property in properties)
                {
                    BuildPropertyRow(target, null, property, _cellInfoCache, null, referencePath);
                }
            }
        }
        finally
        {
            referencePath.EndScope();
        }

        AddPropertyChangedObservers(_cellInfoCache.Children);
        SyncNameWidth();
        RefreshVisibilities(Owner.ViewModel.FilterPattern.FilterText);
        RefreshReadOnlyState(Owner.IsReadOnly);
    }

    private void BuildCategoryRows(object target, ReferencePath referencePath)
    {
        var vm = Owner.ViewModel;
        var categories = vm.Categories.ToList();

        if (vm.CustomPropertyOrderHandler != null)
        {
            categories = vm.CustomPropertyOrderHandler.HandleCategories(target, categories);
        }
        else if (Owner.CategoryOrderStyle == PropertyGridOrderStyle.Alphabetic)
        {
            categories = [.. categories.OrderBy(x => x.Key)];
        }

        var autoCollapse = target.GetType().GetAnyCustomAttribute<AutoCollapseCategoriesAttribute>();

        foreach (var categoryInfo in categories)
        {
            var categoryItem = new TreeViewItem();
            categoryItem.SetLocalizeBinding(HeaderedItemsControl.HeaderProperty, categoryInfo.Key);

            var info = new PropertyGridCellInfo(null)
            {
                ReferencePath = $"{referencePath}[{categoryInfo.Key}]",
                Category = categoryInfo.Key,
                OwnerObject = target,
                Container = categoryItem,
                CellType = PropertyGridCellType.Category
            };
            _cellInfoCache.Add(info);
            _categoryItems.Add(categoryItem);

            List<PropertyDescriptor> properties;
            if (vm.CustomPropertyOrderHandler != null)
            {
                properties = vm.CustomPropertyOrderHandler
                    .HandleProperties(target, categoryInfo.Value, categoryInfo.Key).ToList();
            }
            else
            {
                properties = Owner.PropertyOrderStyle == PropertyGridOrderStyle.Builtin
                    ? categoryInfo.Value
                    : [.. categoryInfo.Value.OrderBy(x => x.DisplayName)];
            }

            foreach (var property in properties)
            {
                BuildPropertyRow(target, null, property, info, categoryItem, referencePath);
            }

            categoryItem.IsExpanded = Owner.AllCategoriesExpanded &&
                                      autoCollapse?.ShouldAutoCollapse(categoryInfo.Key) != true;
            PropertiesTree.Items.Add(categoryItem);
        }
    }

    private List<PropertyDescriptor> GetOrderedRootProperties(object target)
    {
        var vm = Owner.ViewModel;
        if (vm.CustomPropertyOrderHandler != null)
        {
            return vm.CustomPropertyOrderHandler.HandleProperties(target, vm.AllProperties).ToList();
        }

        return Owner.PropertyOrderStyle == PropertyGridOrderStyle.Alphabetic
            ? [.. vm.AllProperties.OrderBy(x => x.DisplayName)]
            : vm.AllProperties;
    }

    private void BuildPropertyRow(
        object target,
        PropertyCellContext? parentContext,
        PropertyDescriptor propertyDescriptor,
        IPropertyGridCellInfoContainer container,
        TreeViewItem? parentItem,
        ReferencePath referencePath)
    {
        referencePath.BeginScope(propertyDescriptor.Name);
        try
        {
            var context = parentContext == null
                ? new PropertyCellContext(null, Owner.RootPropertyGrid ?? Owner, Owner, target, propertyDescriptor)
                : new PropertyCellContext(parentContext, target, propertyDescriptor);

            var isExpandable = propertyDescriptor.IsExpandableType();
            Control? control;

            if (isExpandable)
            {
                var value = propertyDescriptor.GetValue(target);
                control = new TextBlock
                {
                    Text = value?.ToString() ?? string.Empty,
                    VerticalAlignment = VerticalAlignment.Center
                };
                context.CellEdit = control;
            }
            else
            {
                control = Owner.Factories.BuildPropertyControl(context);
            }

            if (control == null)
            {
                return;
            }

            context.Factory?.HandlePropertyChanged(context);

            var nameTextBlock = new TextBlock
            {
                Margin = new Thickness(4),
                VerticalAlignment = VerticalAlignment.Center
            };
            var nameArgs = new CustomNameBlockEventArgs(context, nameTextBlock);
            Owner.RaiseViewEvent(nameArgs);

            var nameControl = nameArgs.CustomNameBlock ?? nameTextBlock;
            if (nameControl == nameTextBlock)
            {
                nameTextBlock.SetInlinesBinding(propertyDescriptor.DisplayName, null,
                    propertyDescriptor.GetCustomAttribute<UnitAttribute>());

                if (propertyDescriptor.GetCustomAttribute<DescriptionAttribute>() is { Description.Length: > 0 } description)
                {
                    nameTextBlock.SetLocalizeBinding(ToolTip.TipProperty, description.Description);
                }
            }

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition(
                Owner.IsAutoNameWidth ? GridLength.Auto : new GridLength(_nameWidth)));
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            _rowGrids.Add(grid);
            grid.Children.Add(nameControl);
            Grid.SetColumn(nameControl, 0);

            control.Margin = new Thickness(4);
            grid.Children.Add(control);
            Grid.SetColumn(control, 1);
            context.Factory?.HandleReadOnlyStateChanged(control, context.IsReadOnly);

            control.GotFocus += (_, _) => Owner.RaiseViewEvent(new PropertyGotFocusEventArgs(context));
            control.LostFocus += (_, _) => Owner.RaiseViewEvent(new PropertyLostFocusEventArgs(context));

            Owner.AppendPropertyOperationUiIfNeed(context, grid, false);

            var item = new TreeViewItem
            {
                Header = grid,
                IsExpanded = Owner.AllCategoriesExpanded
            };

            if (parentItem != null)
            {
                parentItem.Items.Add(item);
            }
            else
            {
                PropertiesTree.Items.Add(item);
            }

            var cellInfo = new PropertyGridCellInfo(context)
            {
                ReferencePath = referencePath.ToString(),
                NameControl = nameControl,
                Category = (container as IPropertyGridCellInfo)?.Category ?? propertyDescriptor.Category,
                OwnerObject = target,
                Target = target,
                Container = (container as IPropertyGridCellInfo)?.Container,
                RowContainer = item,
                CellType = PropertyGridCellType.Cell
            };
            container.Add(cellInfo);

            if (!isExpandable)
            {
                return;
            }

            var expandable = propertyDescriptor.GetValue(target);
            if (expandable == null || _expandableObjectCache.IsExists(expandable))
            {
                return;
            }

            _expandableObjectCache.Add(expandable);
            var builder = new PropertyDescriptorBuilder(expandable);
            var children = builder.GetProperties().Cast<PropertyDescriptor>()
                .Where(x => x.IsBrowsable && !x.IsDefined<IgnoreDataMemberAttribute>())
                .ToList();

            if (Owner.PropertyOrderStyle == PropertyGridOrderStyle.Alphabetic)
            {
                children = [.. children.OrderBy(x => x.DisplayName)];
            }

            foreach (var child in children)
            {
                BuildPropertyRow(expandable, context, child, cellInfo, item, referencePath);
            }
        }
        finally
        {
            referencePath.EndScope();
        }
    }

    private void SyncNameWidth()
    {
        if (Owner.IsAutoNameWidth)
        {
            return;
        }

        foreach (var grid in _rowGrids)
        {
            grid.ColumnDefinitions[0].Width = new GridLength(_nameWidth);
        }
    }

    private static void ChangeReadonlyStateRecursively(IPropertyGridCellInfoContainer container, bool isReadonly)
    {
        if (container is IPropertyGridCellInfo { Context: { Factory: not null, CellEdit: not null } } info)
        {
            info.Context.Factory.HandleReadOnlyStateChanged(info.Context.CellEdit,
                isReadonly || info.Context.IsReadOnly);
        }

        foreach (var cell in container.Children)
        {
            ChangeReadonlyStateRecursively(cell, isReadonly);
        }
    }

    private void AddPropertyChangedObservers(IEnumerable<IPropertyGridCellInfo> cells)
    {
        foreach (var cell in cells)
        {
            cell.CellPropertyChanged += OnCellPropertyChanged;
            AddPropertyChangedObservers(cell.Children);
        }
    }

    private void ClearPropertyChangedObservers(IEnumerable<IPropertyGridCellInfo> cells)
    {
        foreach (var cell in cells)
        {
            cell.CellPropertyChanged -= OnCellPropertyChanged;
            ClearPropertyChangedObservers(cell.Children);
        }
    }

    private void OnCellPropertyChanged(object? sender, CellPropertyChangedEventArgs e)
    {
        if (e.Cell.Context?.Property != null && e.Cell.Context.Property.IsDefined<ConditionTargetAttribute>())
        {
            RefreshVisibilities(Owner.ViewModel.FilterPattern.FilterText);
        }
    }
}
