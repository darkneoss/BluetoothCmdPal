using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace BluetoothExtension;

internal static class DeviceCommandResults
{
    internal static CommandResult Toast(string message, ICommandResult after) =>
        CommandResult.ShowToast(new ToastArgs { Message = message, Result = after });
    internal static bool Run(Func<CancellationToken, Task<bool>> operation)
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        var token = cancellation.Token;
        // The adapter is invoked on the pool, including any synchronous work before its first await.
        var task = Task.Run(() => operation(token));
        try { return task.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult(); }
        finally
        {
            cancellation.Cancel();
            _ = task.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }
    internal static async Task RefreshAsync(DeviceStore store, bool force)
    {
        try { await store.RefreshBatteryAsync(force).ConfigureAwait(false); } catch (Exception) { }
    }
}
internal abstract partial class AudioCommand : InvokableCommand
{
    private readonly IAudioConnector _connector;
    private readonly Device _device;
    private readonly bool _connect;
    private readonly ICommandResult _after;
    private int _running;
    protected AudioCommand(IAudioConnector connector, Device device, bool connect, ICommandResult after)
    {
        _connector = connector; _device = device; _connect = connect; _after = after;
        Name = connect ? "Connect" : "Disconnect";
    }
    public override ICommandResult Invoke()
    {
        if (Interlocked.Exchange(ref _running, 1) != 0) return _after;
        try
        {
            var success = DeviceCommandResults.Run(ct => _connect ? _connector.ConnectAsync(_device, ct) : _connector.DisconnectAsync(_device, ct));
            return DeviceCommandResults.Toast(success ? $"{(_connect ? "Connecting" : "Disconnecting")} {_device.Name}…"
                : $"Could not {Name.ToLowerInvariant()} {_device.Name}", _after);
        }
        catch (Exception ex)
        {
            return DeviceCommandResults.Toast(ex is TimeoutException or OperationCanceledException ? "Bluetooth request timed out" : "Bluetooth request failed", _after);
        }
        finally { Interlocked.Exchange(ref _running, 0); }
    }
}
internal sealed partial class ConnectCommand(IAudioConnector connector, Device device, ICommandResult after)
    : AudioCommand(connector, device, true, after) { }
internal sealed partial class DisconnectCommand(IAudioConnector connector, Device device, ICommandResult after)
    : AudioCommand(connector, device, false, after) { }

internal sealed partial class OpenBluetoothSettingsCommand : InvokableCommand
{
    private readonly ICommandResult _after;
    internal OpenBluetoothSettingsCommand(ICommandResult? after = null) { Name = "Open Bluetooth settings"; Icon = Icons.Bluetooth; _after = after ?? CommandResult.KeepOpen(); }
    public override ICommandResult Invoke()
    {
        try
        {
            return DeviceCommandResults.Toast(ShellHelpers.OpenInShell("ms-settings:bluetooth")
                ? "Opening Bluetooth settings" : "Could not open Bluetooth settings", _after);
        }
        catch (Exception) { return DeviceCommandResults.Toast("Could not open Bluetooth settings", _after); }
    }
}
internal sealed partial class RefreshBatteryCommand : InvokableCommand
{
    private readonly DeviceStore _store;
    private readonly ICommandResult _after;
    internal RefreshBatteryCommand(DeviceStore store, ICommandResult after) { _store = store; _after = after; Name = "Refresh battery"; }
    public override ICommandResult Invoke()
    {
        _ = Task.Run(() => DeviceCommandResults.RefreshAsync(_store, true));
        return DeviceCommandResults.Toast("Refreshing battery…", _after);
    }
}
internal sealed partial class ToggleRadioCommand : InvokableCommand
{
    private readonly IRadioControl _radio;
    private readonly bool _on;
    private readonly ICommandResult _after;
    internal ToggleRadioCommand(IRadioControl radio, bool on, ICommandResult after)
    {
        _radio = radio; _on = on; _after = after; Name = on ? "Turn Bluetooth on" : "Turn Bluetooth off";
    }
    public override ICommandResult Invoke()
    {
        try
        {
            var success = DeviceCommandResults.Run(ct => _radio.SetStateAsync(_on, ct));
            return DeviceCommandResults.Toast(success ? (_on ? "Bluetooth turned on" : "Bluetooth turned off") : "Could not change Bluetooth state", _after);
        }
        catch (Exception) { return DeviceCommandResults.Toast("Could not change Bluetooth state", _after); }
    }
}
