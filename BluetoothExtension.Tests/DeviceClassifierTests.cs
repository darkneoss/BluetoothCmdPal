using BluetoothExtension;
using Xunit;

namespace BluetoothExtension.Tests;

public sealed class DeviceClassifierTests
{
    [Fact] public void FromCod_Headphones() => Assert.Equal(DeviceKind.Headphones, DeviceClassifier.FromCod(4, 6));
    [Fact] public void FromCod_HandsFree_IsHeadset() => Assert.Equal(DeviceKind.Headset, DeviceClassifier.FromCod(4, 2));
    [Fact] public void FromCod_Mouse() => Assert.Equal(DeviceKind.Mouse, DeviceClassifier.FromCod(5, 0x20));
    [Fact] public void FromCod_Keyboard() => Assert.Equal(DeviceKind.Keyboard, DeviceClassifier.FromCod(5, 0x10));
    [Fact] public void FromCod_Gamepad() => Assert.Equal(DeviceKind.Gamepad, DeviceClassifier.FromCod(5, 0x02));
    [Fact] public void FromAppearance_HidMouse() => Assert.Equal(DeviceKind.Mouse, DeviceClassifier.FromAppearance(0x03C2));
    [Fact] public void FromAppearance_Earbud() => Assert.Equal(DeviceKind.Headphones, DeviceClassifier.FromAppearance(37 << 6 | 1));
    [Fact] public void Classify_PrefersClassicCod()
    {
        var le = TestDevices.Endpoint("le", transport: Transport.LowEnergy) with { Appearance = 0x03C2 };
        var classic = TestDevices.Endpoint() with { CodMajor = 4, CodMinor = 6 };
        Assert.Equal(DeviceKind.Headphones, DeviceClassifier.Classify(new[] { le, classic }));
    }
}
