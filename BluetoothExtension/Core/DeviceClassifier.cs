using System.Collections.Generic;
using System.Linq;

namespace BluetoothExtension;

public static class DeviceClassifier
{
    public static DeviceKind FromCod(ushort major, ushort minor) => major switch
    {
        2 => DeviceKind.Phone,
        4 => minor switch { 1 or 2 => DeviceKind.Headset, 5 or 7 or 10 => DeviceKind.Speaker, _ => DeviceKind.Headphones },
        5 => (minor >> 4) switch
        {
            1 or 3 => DeviceKind.Keyboard,
            2 => DeviceKind.Mouse,
            _ => (minor & 0xF) is 1 or 2 ? DeviceKind.Gamepad : DeviceKind.Other,
        },
        _ => DeviceKind.Other,
    };

    public static DeviceKind FromAppearance(ushort appearance) => (appearance >> 6) switch
    {
        1 => DeviceKind.Phone,
        15 => (appearance & 0x3F) switch { 1 => DeviceKind.Keyboard, 2 => DeviceKind.Mouse, 3 or 4 => DeviceKind.Gamepad, _ => DeviceKind.Other },
        37 => (appearance & 0x3F) == 2 ? DeviceKind.Headset : DeviceKind.Headphones,
        33 => DeviceKind.Speaker,
        41 => DeviceKind.Headphones,
        _ => DeviceKind.Other,
    };

    public static DeviceKind Classify(IEnumerable<EndpointState> endpoints)
    {
        var all = endpoints.ToArray();
        foreach (var endpoint in all)
            if (endpoint.Transport == Transport.Classic && endpoint.CodMajor is { } major && endpoint.CodMinor is { } minor)
                return FromCod(major, minor);
        foreach (var endpoint in all)
            if (endpoint.Transport == Transport.LowEnergy && endpoint.Appearance is { } appearance)
                return FromAppearance(appearance);
        return DeviceKind.Other;
    }
}
