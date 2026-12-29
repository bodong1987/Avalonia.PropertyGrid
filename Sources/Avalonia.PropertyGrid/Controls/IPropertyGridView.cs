namespace Avalonia.PropertyGrid.Controls;

/// <summary>
/// Available property grid views.
/// </summary>
public enum PropertyGridViewType
{
    /// <summary>
    /// The tiled (category Expander based) view, similar to the DevExpress OfficeView.
    /// </summary>
    Tiled,

    /// <summary>
    /// The classic tree view, similar to the standard WinForms PropertyGrid.
    /// </summary>
    Tree
}

/// <summary>
/// Interface of a property grid view. A view owns the generated cells and can be
/// swapped at runtime through <see cref="PropertyGrid.ViewType"/>.
/// </summary>
public interface IPropertyGridView
{
    /// <summary>
    /// Gets the view type of this instance.
    /// </summary>
    PropertyGridViewType ViewType { get; }

    /// <summary>
    /// Gets the property grid that owns this view.
    /// </summary>
    PropertyGrid Owner { get; }

    /// <summary>
    /// Gets or sets whether the name/value header is visible.
    /// </summary>
    bool IsTitleVisible { get; set; }

    /// <summary>
    /// Gets or sets the width of the name column.
    /// </summary>
    double NameWidth { get; set; }

    /// <summary>
    /// Rebuilds all cells.
    /// </summary>
    void Refresh();

    /// <summary>
    /// Re-applies the current filter to all cells.
    /// </summary>
    /// <param name="filterText">The filter text.</param>
    void RefreshVisibilities(string? filterText);

    /// <summary>
    /// Re-applies the readonly state to all cells.
    /// </summary>
    /// <param name="isReadOnly">The readonly state of the owner grid.</param>
    void RefreshReadOnlyState(bool isReadOnly);

    /// <summary>
    /// Called when this view becomes the active view.
    /// </summary>
    void OnEnterState();

    /// <summary>
    /// Called when this view stops being the active view.
    /// </summary>
    void OnLeaveState();

    /// <summary>
    /// Gets the expandable object cache.
    /// </summary>
    IExpandableObjectCache GetExpandableObjectCache();

    /// <summary>
    /// Gets the cell information cache.
    /// </summary>
    IPropertyGridCellInfoCache GetCellInfoCache();

    /// <summary>
    /// Expands all categories.
    /// </summary>
    void ExpandAllCategories();

    /// <summary>
    /// Collapses all categories.
    /// </summary>
    void CollapseAllCategories();
}
