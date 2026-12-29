using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.PropertyGrid.Utils;
using Avalonia.VisualTree;

namespace Avalonia.PropertyGrid.Controls.Implements;

internal class PropertyGridCellInfoContainer : IPropertyGridCellInfoContainer
{
    private readonly List<IPropertyGridCellInfo> _children = [];

    public IPropertyGridCellInfo[] Children => [.. _children];

    public virtual void Add(IPropertyGridCellInfo cellInfo)
    {
        if (!_children.Contains(cellInfo))
        {
            _children.Add(cellInfo);

            cellInfo.AddPropertyChangedObserver();
        }
    }

    public virtual void Clear()
    {
        foreach (var child in _children)
        {
            child.Clear();
        }

        _children.Clear();
    }

    public virtual void Remove(IPropertyGridCellInfo cellInfo)
    {
        cellInfo.RemovePropertyChangedObserver();

        _ = _children.Remove(cellInfo);
    }

    public int Count => _children.Count;
}

internal class PropertyGridCellInfo : PropertyGridCellInfoContainer, IPropertyGridCellInfo
{
    public PropertyCellContext? Context { get; }

    public string? ReferencePath { get; set; }

    public PropertyGridCellType CellType { get; set; }

    public Control? NameControl { get; set; }

    public Control? CellEdit => Context?.CellEdit;

    public PropertyDescriptor? Property => Context?.Property;

    public string? Category { get; set; }

    public object? OwnerObject { get; set; }

    public object? Target { get; set; }

    public Control? Container { get; set; }

    /// <summary>
    /// Gets or sets the row container used by tree-like views.
    /// </summary>
    public Control? RowContainer { get; set; }

    public ICellEditFactory? Factory => Context?.Factory;

    /// <summary>
    /// Occurs when [cell property changed].
    /// </summary>
    public event EventHandler<CellPropertyChangedEventArgs>? CellPropertyChanged;

    public override string ToString() => ReferencePath ?? string.Empty;

    public bool IsVisible
    {
        get;
        set
        {
            if (field != value)
            {
                if (NameControl != null)
                {
                    NameControl.IsVisible = value;
                }

                if (CellEdit != null)
                {
                    CellEdit.IsVisible = value;
                }

                if (Container != null && CellEdit == null && NameControl == null)
                {
                    Container.IsVisible = value;
                }

                if (RowContainer != null)
                {
                    RowContainer.IsVisible = value;
                }

                field = value;
            }
        }
    } = true;

    public PropertyGridCellInfo(PropertyCellContext? context) => Context = context;

    public override void Clear()
    {
        RemovePropertyChangedObserver();

        base.Clear();
    }

    public void AddPropertyChangedObserver()
    {
        if (Target is INotifyPropertyChanged npc2)
        {
            npc2.PropertyChanged += OnPropertyChanged;
        }
        else if (Target is IEnumerable<INotifyPropertyChanged> npcs2)
        {
            foreach (var n in npcs2)
            {
                n.PropertyChanged += OnPropertyChanged;
            }
        }
    }

    public void RemovePropertyChangedObserver()
    {
        if (Target is INotifyPropertyChanged npc)
        {
            npc.PropertyChanged -= OnPropertyChanged;
        }
        else if (Target is IEnumerable<INotifyPropertyChanged> npcs)
        {
            foreach (var n in npcs)
            {
                n.PropertyChanged -= OnPropertyChanged;
            }
        }
    }

    /// <inheritdoc />
    public void UpdateHighlightedText(string? filterText)
    {
        if (NameControl is TextBlock nameTextBlock)
        {
            nameTextBlock.UpdateHighlightedText(filterText);
        }

        if (Container == null)
        {
            return;
        }

        var header = (Container as HeaderedContentControl)?.Header ?? (Container as HeaderedItemsControl)?.Header;
        if (header is TextBlock headerTextBlock)
        {
            headerTextBlock.UpdateHighlightedText(filterText);
            return;
        }

        var textBlock = Container.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault();
        textBlock?.UpdateHighlightedText(filterText);
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Property != null && e.PropertyName == Property.Name)
        {
            Debug.Assert(Context != null);

            _ = (Factory?.HandlePropertyChanged(Context));

            CellPropertyChanged?.Invoke(this, new CellPropertyChangedEventArgs(this));
        }
    }
}

internal class PropertyGridCellInfoCache : PropertyGridCellInfoContainer, IPropertyGridCellInfoCache;