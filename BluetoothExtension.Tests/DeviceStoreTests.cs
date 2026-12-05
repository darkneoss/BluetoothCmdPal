using System;
using System.Linq;
using System.Threading.Tasks;
using BluetoothExtension;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace BluetoothExtension.Tests;

public sealed class DeviceStoreTests
{
    private sealed class Fixture : IDisposable
    {
        internal FakeTimeProvider Time { get; } = new();
        internal FakeDeviceSource Source { get; } = new();
        internal FakeBatteryReader Battery { get; } = new();
        internal DeviceStore Store { get; }
        internal Fixture() { Store = new(Source, Battery, Time); Store.Start(); }
        internal void Add(string id = "a", bool connected = true, int generation = 1) => Source.Sink.Upsert(generation, TestDevices.Endpoint(id, connected));
        public void Dispose() => Store.Dispose();
    }
    [Fact] public void Upsert_RaisesChangedOnceAfterDebounce()
    {
        using var f = new Fixture(); var changed = 0; f.Store.Changed += (_, _) => changed++;
        f.Add("a"); f.Add("b"); f.Add("c");
        f.Time.Advance(DeviceStore.Debounce - TimeSpan.FromMilliseconds(1)); Assert.Equal(0, changed);
        f.Time.Advance(TimeSpan.FromMilliseconds(1)); Assert.Equal(1, changed);
    }
    [Fact] public void OldGenerationCallbacksIgnored()
    {
        using var f = new Fixture(); f.Add(); f.Source.Sink.Stopped(1, true); f.Time.Advance(DeviceStore.RestartBackoff[0]);
        f.Add("b", generation: 1); f.Source.Sink.Remove(1, "a"); f.Source.Sink.EnumerationCompleted(1); f.Source.Sink.Stopped(1, true);
        Assert.Equal("a", Assert.Single(f.Store.Devices).Key); Assert.False(f.Store.IsEnumerated);
        f.Time.Advance(TimeSpan.FromSeconds(30)); Assert.Equal(2, f.Source.Starts.Count);
    }
    [Fact] public void Restart_KeepsDevicesUntilEnumerationCompleted()
    {
        using var f = new Fixture(); f.Add(); f.Source.Sink.Stopped(1, true); f.Time.Advance(DeviceStore.RestartBackoff[0]);
        Assert.Single(f.Store.Devices); Assert.Equal(new[] { 1, 2 }, f.Source.Starts);
    }
    [Fact] public void EnumerationCompleted_PrunesUnseen()
    {
        using var f = new Fixture(); f.Add("a"); f.Add("b"); f.Source.Sink.Stopped(1, true);
        f.Time.Advance(DeviceStore.RestartBackoff[0]); f.Add("b", generation: 2);
        Assert.Equal(2, f.Store.Devices.Count); f.Source.Sink.EnumerationCompleted(2);
        Assert.Equal("b", Assert.Single(f.Store.Devices).Key); Assert.True(f.Store.IsEnumerated);
    }
    [Fact] public void UnexpectedStop_RestartsWithBackoff()
    {
        using var f = new Fixture();
        var delays = new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(2) };
        for (var i = 0; i < delays.Length; i++)
        {
            f.Source.Sink.Stopped(i + 1, true); f.Time.Advance(delays[i] - TimeSpan.FromMilliseconds(1));
            Assert.Equal(i + 1, f.Source.Starts.Count); f.Time.Advance(TimeSpan.FromMilliseconds(1));
            Assert.Equal(i + 2, f.Source.Starts.Count);
        }
    }
    [Fact] public void Backoff_ResetsAfterEnumerationCompleted()
    {
        using var f = new Fixture(); f.Source.Sink.Stopped(1, true); f.Time.Advance(TimeSpan.FromSeconds(5));
        f.Source.Sink.EnumerationCompleted(2); f.Source.Sink.Stopped(2, true); f.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(new[] { 1, 2, 3 }, f.Source.Starts);
    }
    [Fact] public void ConnectFlip_ReadsAfterFiveSeconds()
    {
        using var f = new Fixture(); f.Add(connected: false); f.Add(); f.Battery.Value("a", 82);
        f.Time.Advance(TimeSpan.FromSeconds(4)); Assert.Equal(0, f.Battery.Calls("a"));
        f.Time.Advance(TimeSpan.FromSeconds(1)); Assert.Equal(1, f.Battery.Calls("a"));
    }
    [Fact] public void Poll_ReadsOnlyConnected()
    {
        using var f = new Fixture(); f.Add("a"); f.Add("b", false); f.Time.Advance(DeviceStore.PollInterval);
        Assert.True(f.Battery.Calls("a") > 0); Assert.Equal(0, f.Battery.Calls("b"));
    }
    [Fact] public async Task Read_HangingDevice_AbandonedAtBudget_OthersRead()
    {
        using var f = new Fixture(); f.Add("hang"); f.Add("b"); f.Add("c"); var hanging = f.Battery.Hang("hang");
        f.Battery.Value("b", 82); f.Battery.Value("c", 64);
        var round = f.Store.RefreshBatteryAsync(true); f.Time.Advance(DeviceStore.ReadBudget); await round;
        Assert.False(hanging.Task.IsCompleted); Assert.Equal(1, f.Battery.Calls("c"));
        Assert.Equal(64, f.Store.Devices.Single(d => d.Key == "c").Battery!.Percent);
        hanging.SetResult(10);
    }
    [Fact] public async Task Read_MaxTwoConcurrent()
    {
        using var f = new Fixture(); f.Add("a"); f.Add("b"); f.Add("c");
        var a = f.Battery.Hang("a"); var b = f.Battery.Hang("b"); f.Battery.Value("c", 70);
        var round = f.Store.RefreshBatteryAsync(true); Assert.Equal(2, f.Battery.MaxConcurrency); Assert.Equal(0, f.Battery.Calls("c"));
        a.SetResult(60); b.SetResult(50); await round; Assert.Equal(2, f.Battery.MaxConcurrency); Assert.Equal(1, f.Battery.Calls("c"));
    }
    [Theory] [InlineData(255)] [InlineData(-1)] public async Task Read_OutOfRange_Ignored(int value)
    {
        using var f = new Fixture(); f.Add(); f.Battery.Value("a", value); await f.Store.RefreshBatteryAsync(true);
        Assert.Null(Assert.Single(f.Store.Devices).Battery);
    }
    [Fact] public async Task Read_Null_KeepsPreviousReading()
    {
        using var f = new Fixture(); f.Add(); f.Battery.Value("a", 82); await f.Store.RefreshBatteryAsync(true);
        var previous = Assert.Single(f.Store.Devices).Battery; f.Time.Advance(TimeSpan.FromSeconds(1));
        f.Battery.Value("a", null); await f.Store.RefreshBatteryAsync(true); Assert.Equal(previous, Assert.Single(f.Store.Devices).Battery);
    }
    [Fact] public async Task Read_ResultForRemovedDevice_Ignored()
    {
        using var f = new Fixture(); f.Add(); var read = f.Battery.Hang("a"); var round = f.Store.RefreshBatteryAsync(true);
        f.Source.Sink.Remove(1, "a"); read.SetResult(82); await round; Assert.Empty(f.Store.Devices);
    }
    [Fact] public async Task Refresh_DuringRound_SetsPendingOnce()
    {
        using var f = new Fixture(); f.Add(); var read = f.Battery.Hang("a"); var round = f.Store.RefreshBatteryAsync(true);
        var second = f.Store.RefreshBatteryAsync(true); var third = f.Store.RefreshBatteryAsync(true);
        Assert.Same(round, second); Assert.Same(round, third);
        read.SetResult(82); await Task.WhenAll(round, second, third);
        Assert.Equal(1, f.Battery.Calls("a")); // pending round skips attempts younger than 30 seconds

        // A longer round has eligible old attempts: coalesced requests cause exactly one reread.
        using var longRound = new Fixture();
        var completions = new TaskCompletionSource<int?>[14];
        for (var i = 0; i < completions.Length; i++)
        {
            var key = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            longRound.Add(key); completions[i] = longRound.Battery.Hang(key);
        }
        longRound.Battery.Value("0", 73);
        var running = longRound.Store.RefreshBatteryAsync(true);
        for (var i = 2; i <= 12; i += 2)
        {
            var called = longRound.Battery.WhenCalled(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            longRound.Time.Advance(TimeSpan.FromSeconds(6));
            completions[i - 2].SetResult(null); completions[i - 1].SetResult(null); await called;
            await longRound.Battery.WhenCalled((i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        longRound.Time.Advance(TimeSpan.FromSeconds(1));
        var pending = longRound.Store.RefreshBatteryAsync(true);
        Assert.Same(pending, longRound.Store.RefreshBatteryAsync(true));
        completions[12].SetResult(60); completions[13].SetResult(70); await Task.WhenAll(running, pending);
        Assert.Equal(2, longRound.Battery.Calls("0")); Assert.Equal(2, longRound.Battery.Calls("1"));
        Assert.Equal(2, longRound.Battery.Calls("2")); Assert.Equal(1, longRound.Battery.Calls("4"));
        Assert.Equal(73, longRound.Store.Devices.Single(d => d.Key == "0").Battery!.Percent);
    }
    [Fact] public async Task Refresh_NotForced_SkipsFreshReadings()
    {
        using var f = new Fixture(); f.Add(); f.Battery.Value("a", 82); await f.Store.RefreshBatteryAsync(true);
        await f.Store.RefreshBatteryAsync(false); Assert.Equal(1, f.Battery.Calls("a"));
    }
    [Fact] public async Task Refresh_NotForced_SkipsRecentAttemptWithoutReading()
    {
        using var f = new Fixture(); f.Add(); f.Battery.Value("a", null); f.Battery.Value("a", null);
        await f.Store.RefreshBatteryAsync(false); await f.Store.RefreshBatteryAsync(false);
        Assert.Equal(1, f.Battery.Calls("a"));
        f.Time.Advance(DeviceStore.StaleAfter + TimeSpan.FromSeconds(1));
        await f.Store.RefreshBatteryAsync(false); Assert.Equal(2, f.Battery.Calls("a"));
    }
    [Fact] public async Task Dispose_ThenCallbacks_NoChangedNoThrow()
    {
        using var f = new Fixture(); var changed = 0; f.Store.Changed += (_, _) => changed++;
        f.Add(); var read = f.Battery.Hang("a"); var round = f.Store.RefreshBatteryAsync(true); f.Store.Dispose();
        f.Add("late"); f.Source.Sink.Remove(1, "a"); f.Source.Sink.EnumerationCompleted(1); f.Source.Sink.Stopped(1, true);
        read.SetResult(82); await round; f.Time.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(0, changed); Assert.Null(Assert.Single(f.Store.Devices).Battery); Assert.False(f.Store.IsEnumerated);
    }
    [Fact] public async Task Dispose_StopsSourceWithoutWaiting()
    {
        using var f = new Fixture(); f.Add(); var read = f.Battery.Hang("a"); var round = f.Store.RefreshBatteryAsync(true);
        f.Store.Dispose(); Assert.Equal(1, f.Source.Stops); Assert.False(read.Task.IsCompleted);
        await round; f.Store.Dispose(); Assert.Equal(1, f.Source.Stops); read.SetResult(null);
    }
}
