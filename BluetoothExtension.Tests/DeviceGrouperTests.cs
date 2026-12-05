using System;
using System.Collections.Generic;
using BluetoothExtension;
using Xunit;

namespace BluetoothExtension.Tests;

public sealed class DeviceGrouperTests
{
    [Fact] public void Group_AppliesAlias_KeepsWindowsName()
    {
        var endpoint = TestDevices.Endpoint(name: "Windows headset") with { Address = "AABBCCDDEEFF" };
        var device = Assert.Single(DeviceGrouper.Group(new[] { endpoint }, new Dictionary<string, BatteryReading>(),
            new Dictionary<string, string> { ["AABBCCDDEEFF"] = "My headset" }));
        Assert.Equal("My headset", device.Name); Assert.Equal("Windows headset", device.WindowsName);
        var reset = Assert.Single(DeviceGrouper.Group(new[] { endpoint }, new Dictionary<string, BatteryReading>()));
        Assert.Equal("Windows headset", reset.Name);
    }
    [Fact] public void Group_MergesClassicAndLeBySameContainer()
    {
        var id = Guid.NewGuid();
        var devices = DeviceGrouper.Group(new[] {
            TestDevices.Endpoint("le", container: id, transport: Transport.LowEnergy, name: "LE"),
            TestDevices.Endpoint("classic", container: id, name: "Classic") }, new Dictionary<string, BatteryReading>());
        var device = Assert.Single(devices);
        Assert.Equal(2, device.Endpoints.Count);
        Assert.Equal("Classic", device.Name);
        Assert.Equal(id.ToString("D"), device.Key);
    }
    [Fact] public void Group_EmptyContainer_NotMerged() => Assert.Equal(2, DeviceGrouper.Group(new[] {
        TestDevices.Endpoint("a", container: Guid.Empty), TestDevices.Endpoint("b", container: Guid.Empty)
    }, new Dictionary<string, BatteryReading>()).Count);
    [Fact] public void Group_NullContainer_KeyIsEndpointId() => Assert.Equal("endpoint", DeviceGrouper.KeyFor(TestDevices.Endpoint("endpoint")));
    [Fact] public void Group_ConnectedIfAnyEndpointConnected()
    {
        var id = Guid.NewGuid();
        Assert.True(Assert.Single(DeviceGrouper.Group(new[] {
            TestDevices.Endpoint("a", false, id), TestDevices.Endpoint("b", true, id)
        }, new Dictionary<string, BatteryReading>())).IsConnected);
    }
    [Fact] public void Group_AttachesBatteryByKey()
    {
        var reading = new BatteryReading(82, DateTimeOffset.UnixEpoch);
        Assert.Equal(reading, Assert.Single(DeviceGrouper.Group(new[] { TestDevices.Endpoint() },
            new Dictionary<string, BatteryReading> { ["a"] = reading })).Battery);
    }
}
