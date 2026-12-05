using System;
using System.IO;
using System.Threading;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace BluetoothExtension;

public sealed partial class BluetoothExtensionCommandsProvider : CommandProvider
{
    private readonly ICommandItem[] _commands;
    private readonly SettingsManager _settings = new();
    private readonly DeviceStore _store;
    private readonly DevicesPage _page;
    private readonly LowBatteryMonitor _monitor;
    private readonly BatteryBand? _band;
    private readonly ICommandItem[] _bands;
    private int _disposed;
    public BluetoothExtensionCommandsProvider()
    {
        DisplayName = "Paired Devices";
        Icon = IconHelpers.FromRelativePath("Assets\\StoreLogo.png");
        var connector = new UnavailableAudioConnector();
        var radio = new UnavailableRadioControl();
        var aliases = new AliasStore(AliasStore.FromJson(Load("aliases.json")), values => Save("aliases.json", AliasStore.ToJson(values)));
        _store = new DeviceStore(new WatcherDeviceSource(), new BatteryReader(), TimeProvider.System, aliases);
        _page = new DevicesPage(_store, _settings, connector, radio);
        _monitor = new LowBatteryMonitor(_store, Alerts("alerts.json"), Alerts("alerts-critical.json"),
            new ToastNotifier(), () => _settings.Threshold, () => _settings.NotifyLowBattery);
        Settings = _settings.Settings;
        _commands = new[]
        {
            new CommandItem(_page)
            {
                Title = "Bluetooth devices",
                MoreCommands = new IContextItem[]
                {
                    new CommandContextItem(_settings.Settings.SettingsPage) { Title = "Settings" },
                    new CommandContextItem(new TestNotificationCommand()),
                },
            },
            new CommandItem(new OpenBluetoothSettingsCommand())
            {
                Title = "Bluetooth settings",
            },
        };
        try { _band = new BatteryBand(_store, _settings, _page, connector); _bands = new ICommandItem[] { _band }; }
        catch (Exception) { _bands = Array.Empty<ICommandItem>(); }
        _store.Start();
    }
    private static BatteryAlerts Alerts(string file) => new(BatteryAlerts.FromJson(Load(file)), values => Save(file, BatteryAlerts.ToJson(values)));
    private static string Load(string file)
    {
        try { return File.ReadAllText(Path.Combine(SettingsManager.DirectoryPath, file)); }
        catch (IOException) { return "{}"; }
        catch (UnauthorizedAccessException) { return "{}"; }
    }
    private static void Save(string file, string json)
    {
        var path = Path.Combine(SettingsManager.DirectoryPath, file);
        Directory.CreateDirectory(SettingsManager.DirectoryPath);
        File.WriteAllText(path + ".tmp", json);
        File.Move(path + ".tmp", path, overwrite: true);
    }
    public override ICommandItem[] TopLevelCommands() => _commands;
    public override ICommandItem[] GetDockBands() => _bands;
    public override ICommandItem? GetCommandItem(string id) => id == BatteryBand.BandId ? _band : base.GetCommandItem(id);
    public override void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _band?.Dispose(); _monitor.Dispose(); _page.Dispose(); _store.Dispose();
        GC.SuppressFinalize(this); base.Dispose();
    }
}
