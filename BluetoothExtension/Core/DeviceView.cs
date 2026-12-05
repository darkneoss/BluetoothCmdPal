using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BluetoothExtension;

public enum BatteryLevel { Normal, Warning, Critical }
public enum PrimaryAction { Connect, Disconnect, OpenSettings }
public static class DeviceView
{
    public const string ConnectedSection = "Connected", PairedSection = "Paired";
    public static IReadOnlyList<(string Section, Device Device)> Order(IEnumerable<Device> devices) =>
        devices.OrderByDescending(d => d.IsConnected).ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .Select(d => (d.IsConnected ? ConnectedSection : PairedSection, d)).ToArray();

    public static string Subtitle(Device d, DateTimeOffset now)
    {
        var state = d.IsConnected ? "Connected" : "Not connected";
        if (d.Battery is not { } reading) return state;
        var percent = reading.Percent.ToString(CultureInfo.InvariantCulture) + "%";
        return d.IsConnected ? $"{state} · {percent}" : $"{state} · {percent} (last seen {Age(now - reading.At)})";
    }
    private static string Age(TimeSpan age)
    {
        if (age.TotalMinutes < 1) return "just now";
        if (age.TotalHours < 1) return ((int)age.TotalMinutes).ToString(CultureInfo.InvariantCulture) + " min ago";
        if (age.TotalDays < 1) return ((int)age.TotalHours).ToString(CultureInfo.InvariantCulture) + " h ago";
        return ((int)age.TotalDays).ToString(CultureInfo.InvariantCulture) + " d ago";
    }
    public static BatteryLevel Level(int percent, int threshold) => percent <= threshold ? BatteryLevel.Critical : percent < 30 ? BatteryLevel.Warning : BatteryLevel.Normal;
    public static PrimaryAction Primary(Device d, bool connectorAvailable) => d.IsAudio && connectorAvailable
        ? d.IsConnected ? PrimaryAction.Disconnect : PrimaryAction.Connect : PrimaryAction.OpenSettings;
}
