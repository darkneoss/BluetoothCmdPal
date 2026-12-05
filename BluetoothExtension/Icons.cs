using Microsoft.CommandPalette.Extensions.Toolkit;

namespace BluetoothExtension;

internal static class Icons
{
    // Segoe Fluent Icons: Bluetooth E702, Headphone E7F6, Headset E95B,
    // Speakers E7F5, Mouse E962, KeyboardClassic E765, Game E7FC, CellPhone E8EA,
    // Devices E772, Warning E7BA.
    internal static IconInfo Bluetooth => new("\uE702");
    internal static IconInfo For(DeviceKind kind, bool low = false) => new(low ? "\uE7BA" : kind switch
    {
        DeviceKind.Headphones => "\uE7F6", DeviceKind.Headset => "\uE95B", DeviceKind.Speaker => "\uE7F5",
        DeviceKind.Mouse => "\uE962", DeviceKind.Keyboard => "\uE765", DeviceKind.Gamepad => "\uE7FC",
        DeviceKind.Phone => "\uE8EA", _ => "\uE772",
    });
}
