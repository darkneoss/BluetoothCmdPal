using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BluetoothExtension;

public sealed partial class DeviceStore : IDeviceSink, IDisposable
{
    public static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(150), PollInterval = TimeSpan.FromMinutes(5),
        AfterConnectDelay = TimeSpan.FromSeconds(5), StaleAfter = TimeSpan.FromSeconds(60),
        ReadBudget = TimeSpan.FromSeconds(10), PendingRereadAfter = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan[] RestartBackoff = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)];
    private readonly object _gate = new();
    private readonly IDeviceSource _source;
    private readonly IBatteryReader _battery;
    private readonly TimeProvider _time;
    private readonly AliasStore _aliases;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Dictionary<string, (EndpointState State, int Generation)> _endpoints = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BatteryReading> _batteries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _attempts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, object> _incarnations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ITimer> _connectTimers = new(StringComparer.Ordinal);
    private IReadOnlyList<Device> _devices = Array.AsReadOnly(Array.Empty<Device>());
    private ITimer? _debounceTimer, _pollTimer, _restartTimer;
    private Task? _round;
    private bool _pending, _disposed, _enumerated;
    private int _generation, _backoff;

    public DeviceStore(IDeviceSource source, IBatteryReader battery, TimeProvider time, AliasStore? aliases = null)
    {
        _source = source; _battery = battery; _time = time;
        _aliases = aliases ?? new AliasStore(null, _ => { });
    }
    public event EventHandler? Changed;
    public IReadOnlyList<Device> Devices { get { lock (_gate) return _devices; } }
    public bool IsEnumerated { get { lock (_gate) return _enumerated; } }
    public bool HasAlias(Device device) => _aliases.Snapshot.ContainsKey(AliasStore.AliasKey(device));
    public bool SetAlias(Device device, string? alias)
    {
        // Alias persistence is outside the store lock; serialize saves in AliasStore.
        lock (_gate) { if (_disposed) return false; }
        if (!_aliases.Set(AliasStore.AliasKey(device), alias)) return false;
        lock (_gate)
        {
            if (_disposed) return false;
            Rebuild(); Notify(); return true;
        }
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_disposed || _generation != 0) return;
            _generation = 1;
            _debounceTimer = _time.CreateTimer(_ => RaiseChanged(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _pollTimer = _time.CreateTimer(_ => { _ = RefreshBatteryAsync(false); }, null, PollInterval, PollInterval);
        }
        StartSource(1);
    }
    private void StartSource(int generation)
    {
        lock (_gate) { if (_disposed || generation != _generation) return; }
        try { _source.Start(generation, this); }
        catch (Exception) { Stopped(generation, true); }
        // A concurrent Dispose may have called Stop before Start returned.
        bool stop;
        lock (_gate) stop = _disposed;
        if (stop) _source.Stop();
    }
    private bool Accept(int generation) => !_disposed && generation == _generation && generation != 0;

    public void Upsert(int generation, EndpointState endpoint)
    {
        lock (_gate)
        {
            if (!Accept(generation)) return;
            var key = DeviceGrouper.KeyFor(endpoint);
            var connected = _devices.Any(d => d.Key == key && d.IsConnected);
            _endpoints[endpoint.Id] = (endpoint, generation);
            Rebuild();
            if (!connected && _devices.Any(d => d.Key == key && d.IsConnected))
            {
                if (_connectTimers.Remove(key, out var old)) old.Dispose();
                _connectTimers[key] = _time.CreateTimer(_ => AfterConnect(key), null, AfterConnectDelay, Timeout.InfiniteTimeSpan);
            }
            Notify();
        }
    }
    public void Remove(int generation, string endpointId)
    {
        lock (_gate)
        {
            if (!Accept(generation) || !_endpoints.Remove(endpointId)) return;
            Rebuild(); Notify();
        }
    }
    public void EnumerationCompleted(int generation)
    {
        lock (_gate)
        {
            if (!Accept(generation)) return;
            foreach (var id in _endpoints.Where(pair => pair.Value.Generation != generation).Select(pair => pair.Key).ToArray())
                _endpoints.Remove(id);
            _enumerated = true; _backoff = 0;
            _restartTimer?.Dispose(); _restartTimer = null;
            Rebuild(); Notify();
        }
    }
    public void Stopped(int generation, bool unexpected)
    {
        lock (_gate)
        {
            if (!Accept(generation) || !unexpected || _restartTimer is not null) return;
            var delay = RestartBackoff[Math.Min(_backoff++, RestartBackoff.Length - 1)];
            _restartTimer = _time.CreateTimer(_ => Restart(generation), null, delay, Timeout.InfiniteTimeSpan);
        }
    }
    private void Restart(int generation)
    {
        int next;
        lock (_gate)
        {
            if (!Accept(generation)) return;
            _restartTimer?.Dispose(); _restartTimer = null;
            next = ++_generation;
        }
        StartSource(next);
    }
    private void AfterConnect(string key)
    {
        lock (_gate)
        {
            if (_disposed) return;
            if (_connectTimers.Remove(key, out var timer)) timer.Dispose();
        }
        _ = RequestRead(true, key);
    }
    private void Rebuild()
    {
        _devices = DeviceGrouper.Group(_endpoints.Values.Select(value => value.State), _batteries, _aliases.Snapshot);
        var keys = _devices.Select(d => d.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var key in keys) _incarnations.TryAdd(key, new object());
        foreach (var key in _incarnations.Keys.Where(key => !keys.Contains(key)).ToArray()) _incarnations.Remove(key);
        foreach (var key in _batteries.Keys.Where(key => !keys.Contains(key)).ToArray()) _batteries.Remove(key);
        foreach (var key in _attempts.Keys.Where(key => !keys.Contains(key)).ToArray()) _attempts.Remove(key);
        foreach (var key in _connectTimers.Keys.Where(key => !keys.Contains(key)).ToArray())
        {
            _connectTimers[key].Dispose(); _connectTimers.Remove(key);
        }
    }
    // Called only under _gate. The timer callback invokes subscribers outside it.
    private void Notify() => _debounceTimer?.Change(Debounce, Timeout.InfiniteTimeSpan);
    private void RaiseChanged()
    {
        EventHandler? handler;
        lock (_gate) { if (_disposed) return; handler = Changed; }
        if (handler is null) return;
        foreach (EventHandler subscriber in handler.GetInvocationList())
        {
            lock (_gate) { if (_disposed) return; }
            // Runs on a timer thread: an escaping exception would terminate the extension process.
            try { subscriber(this, EventArgs.Empty); }
            catch (Exception) { }
        }
    }

    public Task RefreshBatteryAsync(bool force) => RequestRead(force, null);
    private Task RequestRead(bool force, string? key)
    {
        TaskCompletionSource completion;
        Device[] devices;
        lock (_gate)
        {
            if (_disposed) return Task.CompletedTask;
            if (_round is not null) { _pending = true; return _round; }
            devices = SelectReads(force, key, false);
            if (devices.Length == 0) return Task.CompletedTask;
            completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _round = completion.Task;
        }
        _ = RunRoundsAsync(devices, completion);
        return completion.Task;
    }
    private Device[] SelectReads(bool force, string? key, bool pending)
    {
        var now = _time.GetUtcNow();
        return _devices.Where(d => d.IsConnected && (key is null || d.Key == key) &&
            (pending ? !_attempts.TryGetValue(d.Key, out var at) || now - at > PendingRereadAfter :
                force || ((d.Battery is null || now - d.Battery.At > StaleAfter) &&
                    // Throttle by attempt, not success: GetItems runs on every keystroke, and a device that never
                    // reports battery would otherwise trigger a (possibly 10 s GATT) read each time.
                    (!_attempts.TryGetValue(d.Key, out var tried) || now - tried > StaleAfter)))).ToArray();
    }
    private async Task RunRoundsAsync(Device[] devices, TaskCompletionSource completion)
    {
        try
        {
            using var slots = new SemaphoreSlim(2);
            while (true)
            {
                await Task.WhenAll(devices.Select(d => ReadOneAsync(d, slots))).ConfigureAwait(false);
                lock (_gate)
                {
                    if (_disposed || !_pending) { _round = null; _pending = false; break; }
                    _pending = false;
                    devices = SelectReads(true, null, true);
                    if (devices.Length == 0) { _round = null; break; }
                }
            }
        }
        catch (Exception)
        {
            // Adapters and background timer reads cannot fault an unobserved task.
            lock (_gate) { _round = null; _pending = false; }
        }
        finally { completion.TrySetResult(); }
    }
    private async Task ReadOneAsync(Device device, SemaphoreSlim slots)
    {
        var entered = false;
        try
        {
            await slots.WaitAsync(_lifetime.Token).ConfigureAwait(false); entered = true;
            DateTimeOffset started;
            // A removed and re-added device must not accept the previous incarnation's result.
            object incarnation;
            lock (_gate)
            {
                if (_disposed) return;
                var currentDevice = _devices.FirstOrDefault(d => d.Key == device.Key && d.IsConnected);
                if (currentDevice is null) return;
                device = currentDevice;
                started = _time.GetUtcNow(); _attempts[device.Key] = started;
                incarnation = _incarnations[device.Key];
            }
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            Task<int?>? read = null;
            int? percent;
            try
            {
                read = _battery.ReadAsync(device, cancellation.Token);
                percent = await read.WaitAsync(ReadBudget, _time, _lifetime.Token).ConfigureAwait(false);
            }
            finally
            {
                cancellation.Cancel();
                if (read is not null)
                    _ = read.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
                        TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }
            lock (_gate)
            {
                if (_disposed || percent is not (>= 0 and <= 100) || !_devices.Any(d => d.Key == device.Key)) return;
                if (!_incarnations.TryGetValue(device.Key, out var current) || !ReferenceEquals(current, incarnation)) return;
                if (_batteries.TryGetValue(device.Key, out var previous) && started <= previous.At) return;
                _batteries[device.Key] = new BatteryReading(percent.Value, started);
                Rebuild(); Notify();
            }
        }
        catch (Exception) { /* Timeout, cancellation, and adapter failure leave the previous reading intact. */ }
        finally { if (entered) slots.Release(); }
    }
    public void Dispose()
    {
        ITimer[] timers;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _lifetime.Cancel();
            timers = _connectTimers.Values.Concat(new[] { _debounceTimer, _pollTimer, _restartTimer }.OfType<ITimer>()).ToArray();
            _connectTimers.Clear(); _debounceTimer = null; _pollTimer = null; _restartTimer = null;
        }
        foreach (var timer in timers) timer.Dispose();
        _source.Stop();
        GC.SuppressFinalize(this);
        // Do not dispose the CTS while abandoned/queued reads may still register against its token.
    }
}
