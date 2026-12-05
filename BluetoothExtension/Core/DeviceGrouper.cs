using System;
using System.Collections.Generic;
using System.Linq;

namespace BluetoothExtension;

public static class DeviceGrouper
{
    public static string KeyFor(EndpointState e) => e.ContainerId is { } id && id != Guid.Empty ? id.ToString("D") : e.Id;

    public static IReadOnlyList<Device> Group(IEnumerable<EndpointState> endpoints, IReadOnlyDictionary<string, BatteryReading> batteries,
        IReadOnlyDictionary<string, string>? aliases = null) =>
        Array.AsReadOnly(endpoints.GroupBy(KeyFor, StringComparer.Ordinal).Select(group =>
        {
            var members = group.ToArray();
            var primary = members.FirstOrDefault(e => e.Transport == Transport.Classic) ?? members[0];
            batteries.TryGetValue(group.Key, out var battery);
            var device = new Device(group.Key, primary.Name, DeviceClassifier.Classify(members), Array.AsReadOnly(members), battery);
            return aliases is not null && aliases.TryGetValue(AliasStore.AliasKey(device), out var alias)
                ? device with { Name = alias } : device;
        }).ToArray());
}
