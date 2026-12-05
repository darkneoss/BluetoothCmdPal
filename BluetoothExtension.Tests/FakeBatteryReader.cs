using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BluetoothExtension;

namespace BluetoothExtension.Tests;

internal sealed class FakeBatteryReader : IBatteryReader
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Queue<Task<int?>>> _scripts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _calls = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TaskCompletionSource> _called = new(StringComparer.Ordinal);
    private int _active;
    private int _maxConcurrency;
    internal int MaxConcurrency { get { lock (_gate) return _maxConcurrency; } }
    internal int Calls(string key) { lock (_gate) return _calls.GetValueOrDefault(key); }
    internal Task WhenCalled(string key)
    {
        lock (_gate)
        {
            if (_calls.GetValueOrDefault(key) > 0) return Task.CompletedTask;
            if (!_called.TryGetValue(key, out var signal)) _called[key] = signal = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return signal.Task;
        }
    }
    internal void Value(string key, int? value) => Script(key, Task.FromResult(value));
    internal TaskCompletionSource<int?> Hang(string key)
    {
        var completion = new TaskCompletionSource<int?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Script(key, completion.Task);
        return completion;
    }
    private void Script(string key, Task<int?> value)
    {
        lock (_gate)
        {
            if (!_scripts.TryGetValue(key, out var queue)) _scripts[key] = queue = new();
            queue.Enqueue(value);
        }
    }
    // Deliberately ignores cancellation: the store must bound even a misbehaving adapter.
    public async Task<int?> ReadAsync(Device device, CancellationToken ct)
    {
        Task<int?> task;
        lock (_gate)
        {
            _calls[device.Key] = _calls.GetValueOrDefault(device.Key) + 1;
            _maxConcurrency = Math.Max(_maxConcurrency, ++_active);
            task = _scripts.TryGetValue(device.Key, out var queue) && queue.Count > 0 ? queue.Dequeue() : Task.FromResult<int?>(null);
            if (_called.TryGetValue(device.Key, out var signal)) signal.TrySetResult();
        }
        try { return await task.ConfigureAwait(false); }
        finally { lock (_gate) _active--; }
    }
}
