using System;
using System.Collections.Generic;
using BluetoothExtension;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace BluetoothExtension.Tests;

public sealed class DeviceStoreAliasTests
{
    [Fact] public void SetAlias_RebuildsAndNotifiesAfterDebounce()
    {
        var time = new FakeTimeProvider(); var source = new FakeDeviceSource();
        using var store = new DeviceStore(source, new FakeBatteryReader(), time);
        store.Start(); source.Sink.Upsert(1, TestDevices.Endpoint(name: "Windows mouse")); time.Advance(DeviceStore.Debounce);
        var previous = Assert.Single(store.Devices); var changes = 0; store.Changed += (_, _) => changes++;
        Assert.True(store.SetAlias(previous, "Desk mouse")); Assert.Equal("Windows mouse", previous.Name);
        var current = Assert.Single(store.Devices); Assert.Equal("Desk mouse", current.Name); Assert.Equal("Windows mouse", current.WindowsName);
        Assert.Equal(0, changes); time.Advance(DeviceStore.Debounce); Assert.Equal(1, changes);
        Assert.True(store.SetAlias(current, null)); Assert.Equal("Windows mouse", Assert.Single(store.Devices).Name);
    }
    [Fact] public void SavedAlias_SurvivesContainerChangeByAddress()
    {
        var aliases = new AliasStore(new Dictionary<string, string> { ["AABBCCDDEEFF"] = "Desk" }, _ => { });
        var source = new FakeDeviceSource(); using var store = new DeviceStore(source, new FakeBatteryReader(), new FakeTimeProvider(), aliases);
        store.Start(); source.Sink.Upsert(1, TestDevices.Endpoint(container: Guid.NewGuid()) with { Address = "AABBCCDDEEFF" });
        Assert.Equal("Desk", Assert.Single(store.Devices).Name);
        source.Sink.Remove(1, "a");
        source.Sink.Upsert(1, TestDevices.Endpoint("repaired", container: Guid.NewGuid()) with { Address = "AABBCCDDEEFF" });
        Assert.Equal("Desk", Assert.Single(store.Devices).Name);
    }
}
