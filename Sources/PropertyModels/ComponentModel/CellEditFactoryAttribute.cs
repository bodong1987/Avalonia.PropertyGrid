using System;

namespace PropertyModels.ComponentModel;

/// <summary>
/// Specifies the cell edit factory used for a single property instead of selecting one by factory priority.
/// The factory must implement <c>Avalonia.PropertyGrid.Controls.ICellEditFactory</c>
/// and provide a public parameterless constructor.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class CellEditFactoryAttribute : Attribute
{
    /// <summary>
    /// Gets the factory type.
    /// </summary>
    public Type FactoryType { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="CellEditFactoryAttribute"/> class.
    /// </summary>
    /// <param name="factoryType">The type implementing <c>ICellEditFactory</c>.</param>
    public CellEditFactoryAttribute(Type factoryType)
    {
        FactoryType = factoryType ?? throw new ArgumentNullException(nameof(factoryType));
    }
}
