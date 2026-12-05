using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace BluetoothExtension;

public sealed partial class LowBatteryMonitor : IDisposable
{
    public const int CriticalThreshold = 5;
    private readonly object _evaluationGate = new();
    private readonly DeviceStore _store;
    private readonly BatteryAlerts _alerts;
    private readonly BatteryAlerts _critical;
    private readonly INotifier _notifier;
    private readonly Func<int> _threshold;
    private readonly Func<bool> _enabled;
    private int _disposed;
    public LowBatteryMonitor(DeviceStore store, BatteryAlerts alerts, BatteryAlerts critical, INotifier notifier, Func<int> threshold, Func<bool> enabled)
    {
        _store = store; _alerts = alerts; _critical = critical; _notifier = notifier; _threshold = threshold; _enabled = enabled;
        _store.Changed += OnChanged;
    }
    private void OnChanged(object? sender, EventArgs args)
    {
        // Serialize the two alert engines as one evaluation, even if timer callbacks overlap.
        lock (_evaluationGate) Evaluate();
    }
    private void Evaluate()
    {
        if (Volatile.Read(ref _disposed) != 0) return;
        var threshold = _threshold();
        var snapshot = _store.Devices;
        // Independent persistence: a failed low-state save must not suppress critical evaluation.
        IReadOnlyList<Device> devices = Array.Empty<Device>(), critical = Array.Empty<Device>();
        try { devices = _alerts.Evaluate(snapshot, threshold); } catch (Exception) { }
        if (threshold > CriticalThreshold)
            try { critical = _critical.Evaluate(snapshot, CriticalThreshold); } catch (Exception) { }
        if (!_enabled()) return;
        var criticalKeys = critical.Select(d => d.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var device in critical.Concat(devices.Where(d => !criticalKeys.Contains(d.Key))))
        {
            if (Volatile.Read(ref _disposed) != 0) return;
            try { _notifier.LowBattery(device.Name, device.Battery!.Percent, criticalKeys.Contains(device.Key)); }
            catch (Exception) { /* A notification failure must not break watcher/timer callbacks. */ }
        }
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0) _store.Changed -= OnChanged;
        GC.SuppressFinalize(this);
    }
}
