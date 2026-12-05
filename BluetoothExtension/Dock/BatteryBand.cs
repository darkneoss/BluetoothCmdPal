using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace BluetoothExtension;

internal sealed partial class BatteryBand : WrappedDockItem, IDisposable
{
    internal const string BandId = "darkneoss.bluetooth.battery";
    private readonly object _gate = new();
    private readonly DeviceStore _store;
    private readonly SettingsManager _settings;
    private readonly DevicesPage _page;
    private readonly IAudioConnector _connector;
    private readonly Timer _timer;
    private bool _pending, _disposed;
    internal BatteryBand(DeviceStore store, SettingsManager settings, DevicesPage page, IAudioConnector connector)
        : base(Array.Empty<IListItem>(), BandId, "Bluetooth battery")
    {
        _store = store; _settings = settings; _page = page; _connector = connector; Icon = Icons.Bluetooth;
        _timer = new Timer(UpdateFromTimer, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        try
        {
            Update(); _store.Changed += Changed; _settings.Settings.SettingsChanged += SettingsChanged;
        }
        catch { _timer.Dispose(); throw; }
    }
    private void SettingsChanged(object? sender, Settings args) => Changed(sender, EventArgs.Empty);
    private void Changed(object? sender, EventArgs args)
    {
        lock (_gate)
        {
            if (_disposed || _pending) return;
            _pending = true; _timer.Change(DeviceStore.Debounce, Timeout.InfiniteTimeSpan);
        }
    }
    private void UpdateFromTimer(object? state)
    {
        lock (_gate)
        {
            if (_disposed) return;
            try { Update(); } catch (Exception) { }
            finally { _pending = false; }
        }
    }
    private void Update()
    {
        var entries = BandView.Entries(_store.Devices, _settings.Threshold);
        var items = new List<IListItem>();
        foreach (var entry in entries)
        {
            var context = new List<IContextItem>();
            if (entry.Device.IsAudio && _connector.IsAvailable(entry.Device))
                context.Add(new CommandContextItem(DeviceItemFactory.Primary(entry.Device, _connector, CommandResult.Dismiss())));
            context.Add(new CommandContextItem(new RefreshBatteryCommand(_store, CommandResult.Dismiss())));
            context.Add(new CommandContextItem(new OpenBluetoothSettingsCommand(CommandResult.Dismiss())));
            items.Add(new BatteryBodyItem(_page)
            {
                Title = entry.Title, Icon = Icons.For(entry.Device.Kind, entry.Low),
                // The physical device name is the menu's informational title.
                MoreCommands = WithName(entry.Device.Name, context),
            });
        }
        if (items.Count == 0) items.Add(new BatteryBodyItem(_page) { Title = "No devices", Icon = Icons.Bluetooth,
            MoreCommands = new IContextItem[] { new CommandContextItem(new RefreshBatteryCommand(_store, CommandResult.Dismiss())),
                new CommandContextItem(new OpenBluetoothSettingsCommand(CommandResult.Dismiss())) } });
        Items = items.ToArray();
    }
    private static IContextItem[] WithName(string name, List<IContextItem> context)
    {
        context.Insert(0, new Separator(name));
        return context.ToArray();
    }
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true; _store.Changed -= Changed; _settings.Settings.SettingsChanged -= SettingsChanged; _timer.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}
internal sealed partial class BatteryBodyItem(ICommand command) : ListItem(command), IExtendedAttributesProvider
{
    IDictionary<string, object> IExtendedAttributesProvider.GetProperties()
    {
        var properties = new Dictionary<string, object>(base.GetProperties());
        properties["Microsoft.CommandPalette.Dock.MaxLabelWidth"] = 68d;
        properties["Microsoft.CommandPalette.Dock.MinLabelWidth"] = 52d;
        return properties;
    }
}
