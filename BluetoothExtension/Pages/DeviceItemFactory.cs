using System.Collections.Generic;
using System.Globalization;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace BluetoothExtension;

internal static class DeviceItemFactory
{
    internal static ICommand Primary(Device device, IAudioConnector connector, ICommandResult after) =>
        DeviceView.Primary(device, device.IsAudio && connector.IsAvailable(device)) switch
        {
            PrimaryAction.Connect => new ConnectCommand(connector, device, after),
            PrimaryAction.Disconnect => new DisconnectCommand(connector, device, after),
            _ => new OpenBluetoothSettingsCommand(after),
        };
    internal static ListItem Create(DeviceStore store, SettingsManager settings, IAudioConnector connector, IRadioControl radio, Device device)
    {
        var after = CommandResult.KeepOpen();
        var context = new List<IContextItem>
        {
            new CommandContextItem(new OpenBluetoothSettingsCommand(after)),
            new CommandContextItem(new RefreshBatteryCommand(store, after)),
        };
        if (radio.CanSetState) context.Add(new CommandContextItem(new ToggleRadioCommand(radio, radio.Status != RadioStatus.On, after)));
        context.Add(new CommandContextItem(settings.Settings.SettingsPage) { Title = "Settings" });
        context.Add(new CommandContextItem(new RenamePage(store, device)) { Title = "Rename…" });
        return new ListItem(Primary(device, connector, after))
        {
            Title = device.Name, Subtitle = DeviceView.Subtitle(device, System.DateTimeOffset.UtcNow), Icon = Icons.For(device.Kind),
            Tags = device.Battery is { } battery ? new ITag[] { BatteryTag(battery.Percent, settings.Threshold) } : System.Array.Empty<ITag>(),
            MoreCommands = context.ToArray(),
        };
    }
    private static Tag BatteryTag(int percent, int threshold)
    {
        var level = DeviceView.Level(percent, threshold);
        var (r, g, b) = level switch
        {
            BatteryLevel.Critical => ((byte)220, (byte)60, (byte)60),
            BatteryLevel.Warning => ((byte)210, (byte)150, (byte)0),
            _ => ((byte)60, (byte)170, (byte)100),
        };
        return new Tag(percent.ToString(CultureInfo.InvariantCulture) + "%")
        {
            Foreground = ColorHelpers.FromRgb(r, g, b), Background = ColorHelpers.FromArgb(32, r, g, b),
        };
    }
}
