using System;
using System.Linq;
using BluetoothExtension;
using Xunit;

namespace BluetoothExtension.Tests;

public sealed class DeviceViewTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddDays(3);
    [Fact] public void Order_ConnectedFirstThenByName()
    {
        var result = DeviceView.Order(new[] { TestDevices.Device("z", connected: false, name: "A"),
            TestDevices.Device("b", name: "beta"), TestDevices.Device("a", name: "Alpha") });
        Assert.Equal(new[] { "a", "b", "z" }, result.Select(x => x.Device.Key));
        Assert.Equal(new[] { "Connected", "Connected", "Paired" }, result.Select(x => x.Section));
    }
    [Fact] public void Subtitle_ConnectedWithBattery() => Assert.Equal("Connected · 82%", DeviceView.Subtitle(TestDevices.Device(percent: 82), Now));
    [Fact] public void Subtitle_DisconnectedWithOldReading() => Assert.Equal("Not connected · 64% (last seen 2 h ago)",
        DeviceView.Subtitle(TestDevices.Device(percent: 64, connected: false, at: Now.AddHours(-2)), Now));
    [Fact] public void Subtitle_JustNow() => Assert.Equal("Not connected · 64% (last seen just now)",
        DeviceView.Subtitle(TestDevices.Device(percent: 64, connected: false, at: Now.AddSeconds(-30)), Now));
    [Fact] public void Level_AtThreshold_IsCritical() => Assert.Equal(BatteryLevel.Critical, DeviceView.Level(15, 15));
    [Fact] public void Level_Between_IsWarning() => Assert.Equal(BatteryLevel.Warning, DeviceView.Level(25, 15));
    [Fact] public void Primary_AudioConnected_Disconnect() => Assert.Equal(PrimaryAction.Disconnect, DeviceView.Primary(TestDevices.Device(kind: DeviceKind.Headphones), true));
    [Fact] public void Primary_Mouse_OpenSettings() => Assert.Equal(PrimaryAction.OpenSettings, DeviceView.Primary(TestDevices.Device(), true));
    [Fact] public void Primary_AudioWithoutConnector_OpenSettings() => Assert.Equal(PrimaryAction.OpenSettings, DeviceView.Primary(TestDevices.Device(kind: DeviceKind.Headset), false));
}
