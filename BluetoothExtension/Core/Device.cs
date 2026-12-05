using System;
using System.Collections.Generic;
using System.Linq;

namespace BluetoothExtension;

public enum DeviceKind { Headphones, Headset, Speaker, Mouse, Keyboard, Gamepad, Phone, Other }
public enum Transport { Classic, LowEnergy }
public sealed record EndpointState(string Id, Transport Transport, string Name, Guid? ContainerId,
    bool IsConnected, ushort? CodMajor, ushort? CodMinor, ushort? Appearance, string? Address = null);
public sealed record BatteryReading(int Percent, DateTimeOffset At);
public sealed record Device(string Key, string Name, DeviceKind Kind,
    IReadOnlyList<EndpointState> Endpoints, BatteryReading? Battery)
{
    public string WindowsName { get; init; } = Name;
    public bool IsConnected => Endpoints.Any(e => e.IsConnected);
    public bool IsAudio => Kind is DeviceKind.Headphones or DeviceKind.Headset or DeviceKind.Speaker;
}
