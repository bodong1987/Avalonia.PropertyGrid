using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.Serialization;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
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
/// Classic tree view of a property grid: category rows are root groups and expandable
/// objects become indented child rows instead of nested property grids.
/// Rows are drawn as a compact grid with separators, like a standard PropertyGrid control.
/// </summary>
public partial class PropertyGridTreeView : UserControl, IPropertyGridView
{
    private const double RowHeight = 32;

    private static readonly IBrush SeparatorBrush = new SolidColorBrush(Colors.Gray, 0.45);
    private static readonly IBrush CategoryBrush = new SolidColorBrush(Colors.Gray, 0.16);

    private readonly PropertyGridExpandableCache _expandableObjectCache = new();
    private readonly PropertyGridCellInfoCache _cellInfoCache = new();
    private readonly List<RowInfo> _rows = [];
    private readonly List<RowInfo> _categoryRows = [];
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
    public void RefreshVisibilities(string? filterText)
    {
        Owner.FilterCells(Owner.ViewModel, FilterCategory.Default, filterText);
        ApplyExpansionState();
    }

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
    public void ExpandAllCategories() => SetCategoriesExpanded(true);

    /// <inheritdoc />
    public void CollapseAllCategories() => SetCategoriesExpanded(false);

    private void BuildPropertiesView()
    {
        RowsPanel.Children.Clear();
        _rows.Clear();
        _categoryRows.Clear();
        _rowGrids.Clear();
        ClearPropertyChangedObservers(_cellInfoCache.Children);
        _cellInfoCache.Clear();
        _expandableObjectCache.Clear();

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
                    BuildPropertyRow(target, null, property, _cellInfoCache, null, 0, referencePath);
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
            var headerBorder = new Border
            {
                Background = CategoryBrush,
                BorderBrush = SeparatorBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                MinHeight = RowHeight
            };

            var headerPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            var headerText = new TextBlock
            {
                FontWeight = FontWeight.Bold,
                Margin = new Thickness(2, 2, 2, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            headerText.SetLocalizeBinding(TextBlock.TextProperty, categoryInfo.Key);

            var info = new PropertyGridCellInfo(null)
            {
                ReferencePath = $"{referencePath}[{categoryInfo.Key}]",
                Category = categoryInfo.Key,
                OwnerObject = target,
                RowContainer = headerBorder,
                CellType = PropertyGridCellType.Category
            };
            _cellInfoCache.Add(info);

            var categoryRow = new RowInfo(headerBorder, null, 0) { IsExpanded = true, CellInfo = info };
            _rows.Add(categoryRow);
            _categoryRows.Add(categoryRow);

            headerBorder.PointerPressed += (_, _) => ToggleRow(categoryRow);

            headerPanel.Children.Add(CreateExpandButton(categoryRow));
            headerPanel.Children.Add(headerText);
            headerBorder.Child = headerPanel;
            RowsPanel.Children.Add(headerBorder);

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
                BuildPropertyRow(target, null, property, info, categoryRow, 1, referencePath);
            }

            categoryRow.IsExpanded = Owner.AllCategoriesExpanded &&
                                     autoCollapse?.ShouldAutoCollapse(categoryInfo.Key) != true;
            if (categoryRow.ExpandGlyph != null)
            {
                categoryRow.ExpandGlyph.Text = categoryRow.IsExpanded ? "\u25BC" : "\u25B6";
            }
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

    private Border CreateExpandButton(RowInfo row, double fontSize = 12)
    {
        var glyph = new TextBlock
        {
            FontSize = fontSize,
            Foreground = new SolidColorBrush(Colors.Gray),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Text = row.IsExpanded ? "\u25BC" : "\u25B6"
        };

        var button = new Border
        {
            Background = Brushes.Transparent,
            Width = 16,
            Height = 16,
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = glyph
        };

        button.PointerPressed += (_, e) =>
        {
            ToggleRow(row);
            e.Handled = true;
        };

        row.ExpandGlyph = glyph;
        return button;
    }

    private void BuildPropertyRow(
        object target,
        PropertyCellContext? parentContext,
        PropertyDescriptor propertyDescriptor,
        IPropertyGridCellInfoContainer container,
        RowInfo? parentRow,
        int level,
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
                // An expandable object is a tree node on its own; its type name in the value
                // column would only duplicate what the child rows already express.
                control = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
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
                Margin = new Thickness(4, 2, 4, 2),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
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

            var rowBorder = new Border
            {
                BorderBrush = SeparatorBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                MinHeight = RowHeight
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition(
                Owner.IsAutoNameWidth ? GridLength.Auto : new GridLength(_nameWidth)));
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1)));
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            _rowGrids.Add(grid);

            var namePanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Stretch
            };

            for (var i = 1; i < level; i++)
            {
                namePanel.Children.Add(new Border
                {
                    Width = 20,
                    BorderBrush = SeparatorBrush,
                    BorderThickness = new Thickness(0, 0, 1, 0),
                    VerticalAlignment = VerticalAlignment.Stretch
                });
            }

            var row = new RowInfo(rowBorder, parentRow, level) { IsExpanded = Owner.AllCategoriesExpanded };
            parentRow?.Children.Add(row);
            _rows.Add(row);

            var hasChildren = isExpandable && propertyDescriptor.GetValue(target) is { } expandable &&
                              !_expandableObjectCache.IsExists(expandable);
            if (hasChildren)
            {
                namePanel.Children.Add(CreateExpandButton(row));
            }
            else
            {
                namePanel.Children.Add(new Border { Width = 20 });
            }

            nameControl.VerticalAlignment = VerticalAlignment.Center;
            namePanel.Children.Add(nameControl);
            grid.Children.Add(namePanel);
            Grid.SetColumn(namePanel, 0);

            var verticalSeparator = new Border
            {
                Background = SeparatorBrush,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            grid.Children.Add(verticalSeparator);
            Grid.SetColumn(verticalSeparator, 1);

            // Image editors have no intrinsic size; without a limit they stretch the row.
            if (control is Image image)
            {
                image.MaxHeight = 24;
                image.MaxWidth = 120;
                image.StretchDirection = StretchDirection.DownOnly;
                image.HorizontalAlignment = HorizontalAlignment.Left;
            }

            control.Margin = new Thickness(4, 1, 4, 1);
            control.VerticalAlignment = VerticalAlignment.Center;
            control.HorizontalAlignment = HorizontalAlignment.Stretch;
            grid.Children.Add(control);
            Grid.SetColumn(control, 2);
            context.Factory?.HandleReadOnlyStateChanged(control, context.IsReadOnly);

            control.GotFocus += (_, _) => Owner.RaiseViewEvent(new PropertyGotFocusEventArgs(context));
            control.LostFocus += (_, _) => Owner.RaiseViewEvent(new PropertyLostFocusEventArgs(context));

            var childCountBefore = grid.Children.Count;
            Owner.AppendPropertyOperationUiIfNeed(context, grid, false);
            if (grid.Children.Count > childCountBefore)
            {
                Grid.SetColumn(grid.Children[childCountBefore], 3);
            }

            rowBorder.Child = grid;
            RowsPanel.Children.Add(rowBorder);

            var cellInfo = new PropertyGridCellInfo(context)
            {
                ReferencePath = referencePath.ToString(),
                NameControl = nameControl,
                Category = (container as IPropertyGridCellInfo)?.Category ?? propertyDescriptor.Category,
                OwnerObject = target,
                Target = target,
                RowContainer = rowBorder,
                CellType = PropertyGridCellType.Cell
            };
            container.Add(cellInfo);
            row.CellInfo = cellInfo;

            if (!hasChildren)
            {
                return;
            }

            var expandableValue = propertyDescriptor.GetValue(target)!;
            _expandableObjectCache.Add(expandableValue);
            var builder = new PropertyDescriptorBuilder(expandableValue);
            var children = builder.GetProperties().Cast<PropertyDescriptor>()
                .Where(x => x.IsBrowsable && !x.IsDefined<IgnoreDataMemberAttribute>())
                .ToList();

            if (Owner.PropertyOrderStyle == PropertyGridOrderStyle.Alphabetic)
            {
                children = [.. children.OrderBy(x => x.DisplayName)];
            }

            foreach (var child in children)
            {
                BuildPropertyRow(expandableValue, context, child, cellInfo, row, level + 1, referencePath);
            }
        }
        finally
        {
            referencePath.EndScope();
        }
    }

    private void ToggleRow(RowInfo row)
    {
        row.IsExpanded = !row.IsExpanded;
        if (row.ExpandGlyph != null)
        {
            row.ExpandGlyph.Text = row.IsExpanded ? "\u25BC" : "\u25B6";
        }

        ApplyExpansionState();
    }

    private void SetCategoriesExpanded(bool expanded)
    {
        foreach (var row in _categoryRows)
        {
            row.IsExpanded = expanded;
            if (row.ExpandGlyph != null)
            {
                row.ExpandGlyph.Text = expanded ? "\u25BC" : "\u25B6";
            }
        }

        ApplyExpansionState();
    }

    private void ApplyExpansionState()
    {
        foreach (var row in _rows)
        {
            var ancestorsExpanded = true;
            var parent = row.Parent;
            while (parent != null)
            {
                if (!parent.IsExpanded || parent.CellInfo?.IsVisible == false)
                {
                    ancestorsExpanded = false;
                    break;
                }

                parent = parent.Parent;
            }

            row.Container.IsVisible = ancestorsExpanded && row.CellInfo?.IsVisible != false;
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

    private sealed class RowInfo(Control container, RowInfo? parent, int level)
    {
        public Control Container { get; } = container;
        public RowInfo? Parent { get; } = parent;
        public int Level { get; } = level;
        public bool IsExpanded { get; set; } = true;
        public IPropertyGridCellInfo? CellInfo { get; set; }
        public TextBlock? ExpandGlyph { get; set; }
        public List<RowInfo> Children { get; } = [];
    }
}
