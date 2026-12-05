using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BluetoothExtension;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace BluetoothExtension.Tests;

public sealed class LowBatteryMonitorTests
{
    private sealed class Notifier : INotifier
    {
        internal List<(string Name, int Percent, bool Critical)> Calls { get; } = new();
        internal bool Throws { get; set; }
        public void LowBattery(string deviceName, int percent, bool critical)
        {
            Calls.Add((deviceName, percent, critical)); if (Throws) throw new InvalidOperationException("notification unavailable");
        }
    }
    private sealed class Fixture : IDisposable
    {
        internal FakeTimeProvider Time { get; } = new();
        internal FakeBatteryReader Battery { get; } = new();
        internal DeviceStore Store { get; }
        internal Notifier Notifications { get; } = new();
        internal bool Enabled { get; set; } = true;
        internal int Threshold { get; set; } = 15;
        internal LowBatteryMonitor Monitor { get; }
        internal Fixture()
        {
            var source = new FakeDeviceSource(); Store = new(source, Battery, Time); Store.Start();
            Monitor = new(Store, new BatteryAlerts(null, _ => { }), new BatteryAlerts(null, _ => { }), Notifications, () => Threshold, () => Enabled);
            source.Sink.Upsert(1, TestDevices.Endpoint());
        }
        internal async Task Read(int percent)
        {
            Battery.Value("a", percent); await Store.RefreshBatteryAsync(true); Time.Advance(DeviceStore.Debounce);
        }
        public void Dispose() { Monitor.Dispose(); Store.Dispose(); }
    }
    [Fact] public async Task NotifiesThroughNotifier()
    {
        using var f = new Fixture(); await f.Read(14); Assert.Equal(("Device", 14, false), Assert.Single(f.Notifications.Calls));
    }
    [Fact] public async Task DisabledStillTracksButDoesNotNotify()
    {
        using var f = new Fixture(); f.Enabled = false; await f.Read(14); f.Enabled = true; await f.Read(13);
        Assert.Empty(f.Notifications.Calls); await f.Read(21); await f.Read(14); Assert.Single(f.Notifications.Calls);
    }
    [Fact] public async Task NotifierThrows_DoesNotEscape()
    {
        using var f = new Fixture(); f.Notifications.Throws = true; await f.Read(14); Assert.Single(f.Notifications.Calls);
    }
    [Fact] public async Task Dispose_Unsubscribes()
    {
        using var f = new Fixture(); f.Monitor.Dispose(); await f.Read(14); Assert.Empty(f.Notifications.Calls);
    }
    [Fact] public async Task Critical_NotifiesAtFive()
    {
        using var f = new Fixture(); await f.Read(5);
        Assert.Equal(("Device", 5, true), Assert.Single(f.Notifications.Calls));
    }
    [Fact] public async Task JumpAcrossBoth_OnlyCritical()
    {
        using var f = new Fixture(); await f.Read(20); await f.Read(4);
        Assert.Equal(("Device", 4, true), Assert.Single(f.Notifications.Calls));
    }
    [Fact] public async Task LowThenCritical_TwoNotifications()
    {
        using var f = new Fixture(); await f.Read(14); await f.Read(5);
        Assert.Equal(new[] { ("Device", 14, false), ("Device", 5, true) }, f.Notifications.Calls);
    }
    [Theory] [InlineData(5)] [InlineData(4)]
    public async Task Critical_DisabledWhenThresholdAtOrBelowFive(int threshold)
    {
        using var f = new Fixture(); f.Threshold = threshold; await f.Read(4);
        Assert.Equal(("Device", 4, false), Assert.Single(f.Notifications.Calls));
    }
    [Fact] public async Task Critical_RearmsOnlyAboveTen()
    {
        using var f = new Fixture(); await f.Read(5); await f.Read(10); await f.Read(5);
        Assert.Single(f.Notifications.Calls); await f.Read(11); await f.Read(5);
        Assert.Equal(2, f.Notifications.Calls.Count); Assert.All(f.Notifications.Calls, call => Assert.True(call.Critical));
    }
    [Fact] public async Task DisabledStillTracksCritical()
    {
        using var f = new Fixture(); f.Enabled = false; await f.Read(4); f.Enabled = true; await f.Read(3);
        Assert.Empty(f.Notifications.Calls); await f.Read(11); await f.Read(4);
        Assert.True(Assert.Single(f.Notifications.Calls).Critical);
    }
}
