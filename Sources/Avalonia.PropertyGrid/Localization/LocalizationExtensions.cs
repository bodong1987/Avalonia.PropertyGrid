using System;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.PropertyGrid.Services;
using Avalonia.Utilities;
using PropertyModels.ComponentModel;
using PropertyModels.Localization;

namespace Avalonia.PropertyGrid.Localization;

/// <summary>
/// Class LocalizationExtensions.
/// </summary>
public static class LocalizationExtensions
{
    /// <summary>
    /// Sets the localize binding.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <param name="property">The property.</param>
    /// <param name="name">The name.</param>
    /// <param name="mode">The mode.</param>
    public static void SetLocalizeBinding(this Control control, AvaloniaProperty property, string name, BindingMode mode = BindingMode.Default)
    {
        var source = new LocalizedDataModel(name);
        var binding = new Binding
        {
            Source = source,
            Path = nameof(source.Value),
            Mode = mode
        };

        _ = control.Bind(property, binding);
        control.DataContext = source;

        // 🔥 自动释放：控件销毁时自动 Dispose
        control.Unloaded += ( s, e ) =>
        {
            try
            {
                (source as IDisposable)?.Dispose();
            }
            catch { }
            
            control.DataContext = null;
        };
    }
}

internal class LocalizedDataModel : ReactiveObject
{
    // ReSharper disable once MemberCanBePrivate.Global
    public readonly string Name;

    public string Value
    {
        get
        {
            var localizeService = LocalizationService.Default;

            // in design mode, service maybe unavailable...
            return localizeService[Name];
        }
    }

    private readonly EventHandler<EventArgs> _cultureChangedHandler;

    public LocalizedDataModel(string name)
    {
        Name = name;

        _cultureChangedHandler = OnCultureChanged;

        // Weak subscription: the static LocalizationService must not root every localized model.
        WeakEventHandlerManager.Subscribe<ILocalizationService, EventArgs, LocalizedDataModel>(
            target: LocalizationService.Default,
            eventName: nameof(LocalizationService.Default.OnCultureChanged),
            subscriber: _cultureChangedHandler
        );
    }

    private void OnCultureChanged(object? sender, EventArgs e) => RaisePropertyChanged(nameof(Value));

    protected override void Dispose( bool disposing )
    {
        if ( disposing )
        {
            try
            {
                WeakEventHandlerManager.Unsubscribe<EventArgs, LocalizedDataModel>(
                    target: LocalizationService.Default,
                    eventName: nameof(LocalizationService.Default.OnCultureChanged),
                    subscriber: _cultureChangedHandler
                );
            }
            catch { }
        }

        base.Dispose ( disposing );
    }
}
