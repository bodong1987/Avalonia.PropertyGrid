using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using PropertyModels.ComponentModel.DataAnnotations;

namespace PropertyModels.ComponentModel;

/// <summary>
/// Interface IReactiveObject
/// </summary>
public interface IReactiveObject : INotifyPropertyChanged;

/// <summary>
/// Class MiniReactiveObject.
/// can't support property dependency
/// Implements the <see cref="PropertyModels.ComponentModel.IReactiveObject" />
/// </summary>
/// <seealso cref="PropertyModels.ComponentModel.IReactiveObject" />
public class MiniReactiveObject : IReactiveObject, IDisposable
{
    #region Interfaces
    /// <summary>
    /// Occurs when a property value changes.
    /// </summary>
    [Browsable(false)]
    public event PropertyChangedEventHandler? PropertyChanged;

    private bool _batchUpdating;

    /// <summary>
    /// add batch update support
    /// begin batch update
    /// </summary>
    public void BeginBatchUpdate()
    {
        _batchUpdating = true;
    }

    /// <summary>
    /// finish batch update
    /// </summary>
    public void EndBatchUpdate()
    {
        _batchUpdating = false;
    }

    /// <summary>
    /// Raises the property changed.
    /// </summary>
    /// <param name="propertyName">Name of the property.</param>
    public void RaisePropertyChanged(string propertyName)
    {
        if (!_batchUpdating)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));      
        }
    } 
        
    /// <summary>
    /// help set property
    /// </summary>
    /// <param name="field"></param>
    /// <param name="value"></param>
    /// <param name="propertyName"></param>
    /// <typeparam name="T"></typeparam>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (!EqualityComparer<T>.Default.Equals(field, value))
        {
            field = value;
            System.Diagnostics.Debug.Assert(propertyName != null);
            // ReSharper disable once RedundantSuppressNullableWarningExpression
            RaisePropertyChanged(propertyName!);

            return true;
        }

        return false;
    }
    #endregion

    /// <summary>
    /// Indicates whether this instance has been disposed.
    /// </summary>
    protected bool _disposed = false;
    // ============================
    // 标准 IDisposable（基类实现）
    // ============================
    /// <inheritdoc />
    public void Dispose( )
    {
        Dispose ( true );
        GC.SuppressFinalize ( this );
    }

    /// <summary>
    /// Releases the resources used by this instance.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release managed resources.</param>
    protected virtual void Dispose( bool disposing )
    {
        if ( _disposed )
            return;
        _disposed = true;

        if ( disposing )
        {
            // 清空事件，防止泄漏
            PropertyChanged = null;
        }
    }

    /// <summary>
    /// Finalizes an instance of the <see cref="MiniReactiveObject"/> class.
    /// </summary>
    ~MiniReactiveObject( )
    {
        Dispose ( false );
    }
}


/// <summary>
/// Class ReactiveObject.
/// </summary>
public class ReactiveObject : MiniReactiveObject
{
    #region Properties        
    [NonSerialized]
    private readonly Stack<string> _processStack = new();
    #endregion

    #region Constructor
    /// <summary>
    /// Initializes a new instance of the <see cref="ReactiveObject"/> class.
    /// </summary>
    public ReactiveObject()
    {
        PropertyChanged += ProcessPropertyChanged;

        AutoCollectDependencyInfo();
    }

    [NonSerialized]
    private static readonly Dictionary<Type, Dictionary<string, List<string>>?> MetaCaches = [];

    /// <summary>
    /// Automatics the collect dependency information.
    /// </summary>
    private void AutoCollectDependencyInfo()
    {
        var type = GetType();
        if (MetaCaches.TryGetValue(type, out _))
        {
            return;
        }

        Dictionary<string, List<string>> cache = [];

        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            foreach (var attr in property.GetCustomAttributes<DependsOnPropertyAttribute>())
            {
                foreach (var name in attr.DependencyProperties)
                {
                    if (!cache.TryGetValue(name, out var relevance))
                    {
                        relevance = [];
                        cache.Add(name, relevance);
                    }

                    relevance.Add(property.Name);
                }
            }
        }

        if (cache.Count > 0)
        {
            MetaCaches[type] = cache;
        }
        else
        {
            MetaCaches[type] = null;
        }
    }

    /// <summary>
    /// Gets the cache.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>Dictionary&lt;System.String, List&lt;System.String&gt;&gt;.</returns>
    private static Dictionary<string, List<string>>? GetCache(Type type)
    {
        _ = MetaCaches.TryGetValue(type, out var cache);
        return cache;
    }
    #endregion

    #region Methods                        
    /// <summary>
    /// Processes the property changed.
    /// </summary>
    /// <param name="sender">The sender.</param>
    /// <param name="e">The <see cref="System.ComponentModel.PropertyChangedEventArgs"/> instance containing the event data.</param>
    protected virtual void ProcessPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_processStack.Contains(e.PropertyName!))
        {
            return;
        }

        var relativeProperties = GetCache(GetType());

        if (relativeProperties != null && relativeProperties.TryGetValue(e.PropertyName!, out var relevance))
        {
            try
            {
                _processStack.Push(e.PropertyName!);

                foreach (var r in relevance)
                {
                    RaisePropertyChanged(r);
                }
            }
            finally
            {
                _ = _processStack.Pop();
            }
        }
    }

    #endregion

    // ============================
    // 子类释放：取消自己的事件
    // ============================
    /// <inheritdoc />
    protected override void Dispose( bool disposing )
    {
        if ( disposing )
        {
            PropertyChanged -= ProcessPropertyChanged;
        }

        base.Dispose ( disposing );
    }
}

/// <summary>
/// Class ReactiveObjectExtensions.
/// </summary>
public static class ReactiveObjectExtensions
{
    /// <summary>
    /// Raises event and set value if changed.
    /// </summary>
    /// <typeparam name="TObj">The type of the t object.</typeparam>
    /// <typeparam name="TRet">The type of the t ret.</typeparam>
    /// <param name="reactiveObject">The reactive object.</param>
    /// <param name="backingField">The backing field.</param>
    /// <param name="newValue">The new value.</param>
    /// <param name="propertyName">Name of the property.</param>
    /// <returns>TRet.</returns>
    public static TRet RaiseAndSetIfChanged<TObj, TRet>(this TObj reactiveObject,
        ref TRet backingField,
        TRet newValue,
        [CallerMemberName] string? propertyName = null
    )
        where TObj : IReactiveObject
    {
        if (EqualityComparer<TRet>.Default.Equals(backingField, newValue))
        {
            return newValue;
        }

        backingField = newValue;
        reactiveObject.RaisePropertyChanged(propertyName!);

        return newValue;
    }

    /// <summary>
    /// Raises the property changed.
    /// </summary>
    /// <typeparam name="TSender">The type of the t sender.</typeparam>
    /// <param name="reactiveObject">The reactive object.</param>
    /// <param name="propertyName">Name of the property.</param>
    public static void RaisePropertyChanged<TSender>(this TSender reactiveObject, [CallerMemberName] string? propertyName = null)
        where TSender : IReactiveObject
    {
        if (propertyName != null)
        {
            reactiveObject.RaisePropertyChanged(propertyName);
        }
    }
}