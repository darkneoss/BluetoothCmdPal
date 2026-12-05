using System;
using System.Collections.Generic;
using BluetoothExtension;
using Xunit;

namespace BluetoothExtension.Tests;

public sealed class AliasStoreTests
{
    private static Device WithEndpoints(params EndpointState[] endpoints) => new("key", "Windows", DeviceKind.Other, endpoints, null);
    [Fact] public void AliasKey_PrefersClassicAddress()
    {
        var device = WithEndpoints(TestDevices.Endpoint("le", transport: Transport.LowEnergy) with { Address = "112233445566" },
            TestDevices.Endpoint("classic") with { Address = "AABBCCDDEEFF" });
        Assert.Equal("AABBCCDDEEFF", AliasStore.AliasKey(device));
    }
    [Fact] public void AliasKey_FallsBackToLeAddressThenKey()
    {
        var le = TestDevices.Endpoint("le", transport: Transport.LowEnergy) with { Address = "112233445566" };
        Assert.Equal(le.Address, AliasStore.AliasKey(WithEndpoints(TestDevices.Endpoint(), le)));
        Assert.Equal("key", AliasStore.AliasKey(WithEndpoints(TestDevices.Endpoint())));
    }
    [Fact] public void Set_TrimsAndRemovesBlank()
    {
        var store = new AliasStore(null, _ => { });
        Assert.True(store.Set("a", "  Desk mouse  ")); Assert.Equal("Desk mouse", store.Snapshot["a"]);
        Assert.True(store.Set("a", "  ")); Assert.Empty(store.Snapshot);
        store.Set("a", "Name"); Assert.True(store.Set("a", null)); Assert.Empty(store.Snapshot);
    }
    [Fact] public void Set_TruncatesAt64()
    {
        var store = new AliasStore(null, _ => { }); store.Set("a", new string('x', 70));
        Assert.Equal(new string('x', 64), store.Snapshot["a"]);
    }
    [Fact] public void Set_SavesOnlyOnChange()
    {
        var calls = 0; var store = new AliasStore(null, _ => calls++);
        Assert.False(store.Set("a", null)); Assert.True(store.Set("a", "Mouse"));
        Assert.False(store.Set("a", " Mouse ")); Assert.True(store.Set("a", "")); Assert.Equal(2, calls);
    }
    [Fact] public void AliasJsonRoundTrip()
    {
        var saved = new Dictionary<string, string> { ["AABBCCDDEEFF"] = "Desk \"mouse\"", ["key"] = "Audífonos" };
        var restored = AliasStore.FromJson(AliasStore.ToJson(saved));
        Assert.Equal(saved.Count, restored.Count); foreach (var pair in saved) Assert.Equal(pair.Value, restored[pair.Key]);
    }
    [Fact] public void FromJson_Garbage_IsEmpty()
    {
        Assert.Empty(AliasStore.FromJson("broken")); Assert.Empty(AliasStore.FromJson("[]"));
        Assert.Empty(AliasStore.FromJson("{\"ok\":\"name\",\"bad\":false}"));
    }
    [Fact] public void Set_SaveFailurePreservesPreviousAlias()
    {
        var store = new AliasStore(new Dictionary<string, string> { ["a"] = "Old" }, _ => throw new InvalidOperationException());
        Assert.Throws<InvalidOperationException>(() => store.Set("a", "New")); Assert.Equal("Old", store.Snapshot["a"]);
    }
    [Fact] public void Snapshot_RemainsUnchangedAfterSet()
    {
        var store = new AliasStore(null, _ => { }); store.Set("a", "Old"); var snapshot = store.Snapshot;
        store.Set("a", "New"); Assert.Equal("Old", snapshot["a"]);
    }
}
