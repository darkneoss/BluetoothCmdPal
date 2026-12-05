using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BluetoothExtension;

public sealed record BandEntry(Device Device, string Title, bool Low);
public static class BandView
{
    public const int MaxItems = 4;
    public static IReadOnlyList<BandEntry> Entries(IEnumerable<Device> devices, int threshold) => devices
        .Where(d => d.IsConnected && d.Battery is not null).OrderBy(d => d.Battery!.Percent)
        .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase).Take(MaxItems)
        .Select(d => new BandEntry(d, d.Battery!.Percent.ToString(CultureInfo.InvariantCulture) + "%", d.Battery.Percent <= threshold)).ToArray();
}
