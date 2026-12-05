using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace BluetoothExtension;

// DynamicListPage derives from ListPage and lets filtering match both the alias and Windows name.
internal sealed partial class DevicesPage : DynamicListPage, IDisposable
{
    private readonly DeviceStore _store;
    private readonly SettingsManager _settings;
    private readonly IAudioConnector _connector;
    private readonly IRadioControl _radio;
    private string _search = "";
    private int _disposed;
    internal DevicesPage(DeviceStore store, SettingsManager settings, IAudioConnector connector, IRadioControl radio)
    {
        _store = store; _settings = settings; _connector = connector; _radio = radio;
        Id = BatteryBand.BandId; Name = "Bluetooth devices"; Title = "Bluetooth devices"; Icon = Icons.Bluetooth;
        PlaceholderText = "Search device names";
        _store.Changed += Changed; _radio.StatusChanged += Changed;
        _settings.Settings.SettingsChanged += SettingsChanged;
    }
    private void Changed(object? sender, EventArgs args) { if (Volatile.Read(ref _disposed) == 0) RaiseItemsChanged(); }
    private void SettingsChanged(object? sender, Settings args) => Changed(sender, EventArgs.Empty);
    public override void UpdateSearchText(string oldSearch, string newSearch) { _search = newSearch; RaiseItemsChanged(); }
    public override IListItem[] GetItems()
    {
        if (Volatile.Read(ref _disposed) != 0) return Array.Empty<IListItem>();
        _ = Task.Run(() => DeviceCommandResults.RefreshAsync(_store, false));
        if (_radio.Status == RadioStatus.Off)
            return new IListItem[] { new ListItem(_radio.CanSetState
                ? (ICommand)new ToggleRadioCommand(_radio, true, CommandResult.KeepOpen()) : new OpenBluetoothSettingsCommand()) { Title = "Bluetooth is off", Icon = Icons.Bluetooth } };
        if (_radio.Status == RadioStatus.NoAdapter) return Special("No Bluetooth adapter found");
        if (!_store.IsEnumerated) return Special("Loading…");
        var devices = _store.Devices;
        if (devices.Count == 0) return Special("No paired devices");
        var search = _search.Trim();
        return DeviceView.Order(devices.Where(d => d.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
            || d.WindowsName.Contains(search, StringComparison.OrdinalIgnoreCase))).Select(row =>
            {
                var item = DeviceItemFactory.Create(_store, _settings, _connector, _radio, row.Device);
                item.Section = row.Section;
                return (IListItem)item;
            }).ToArray();
    }
    private static IListItem[] Special(string title) => new IListItem[]
        { new ListItem(new OpenBluetoothSettingsCommand()) { Title = title, Icon = Icons.Bluetooth } };
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _store.Changed -= Changed; _radio.StatusChanged -= Changed; _settings.Settings.SettingsChanged -= SettingsChanged;
        GC.SuppressFinalize(this);
    }
}
