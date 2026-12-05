using System;
using BluetoothExtension;

namespace BluetoothExtension.Tests;

internal static class TestDevices
{
    internal static EndpointState Endpoint(string id = "a", bool connected = true, Guid? container = null,
        Transport transport = Transport.Classic, string name = "Device") =>
        new(id, transport, name, container, connected, null, null, null);

    internal static Device Device(string key = "a", int? percent = null, bool connected = true,
        DeviceKind kind = DeviceKind.Mouse, string name = "Device", DateTimeOffset? at = null) =>
        new(key, name, kind, Array.AsReadOnly(new[] { Endpoint(key, connected) }),
            percent is { } p ? new BatteryReading(p, at ?? DateTimeOffset.UnixEpoch) : null);
}
