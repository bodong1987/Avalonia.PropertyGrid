namespace Avalonia.PropertyGrid.Controls.Implements;

/// <summary>
/// Adapter that exposes the built-in Expander based view through <see cref="IPropertyGridView"/>.
/// The original build logic is kept in <see cref="PropertyGrid"/> so that this view behaves exactly
/// as before; only the view-level lifecycle is delegated here.
/// </summary>
internal class PropertyGridTiledViewAdapter(PropertyGrid owner) : IPropertyGridView
{
    public PropertyGrid Owner => owner;

    public PropertyGridViewType ViewType => PropertyGridViewType.Tiled;

    public bool IsTitleVisible { get; set; } = true;

    public double NameWidth
    {
        get => owner.NameWidth;
        set => owner.ApplyTiledNameWidth(value);
    }

    public void Refresh() => owner.BuildTiledView();

    public void RefreshVisibilities(string? filterText) =>
        owner.FilterCells(owner.ViewModel, FilterCategory.Default, filterText);

    public void RefreshReadOnlyState(bool isReadOnly) => owner.RefreshTiledReadOnlyState(isReadOnly);

    public void OnEnterState()
    {
    }

    public void OnLeaveState()
    {
    }

    public IExpandableObjectCache GetExpandableObjectCache() => owner.GetTiledExpandableObjectCache();

    public IPropertyGridCellInfoCache GetCellInfoCache() => owner.GetTiledCellInfoCache();

    public void ExpandAllCategories() => owner.SetTiledCategoriesExpanded(true);

    public void CollapseAllCategories() => owner.SetTiledCategoriesExpanded(false);
}
