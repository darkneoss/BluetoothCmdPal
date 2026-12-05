using System;
using System.Threading;
using System.Threading.Tasks;

namespace BluetoothExtension;

internal sealed class UnavailableBatteryReader : IBatteryReader
{
    public Task<int?> ReadAsync(Device device, CancellationToken ct) => Task.FromResult<int?>(null);
}
internal sealed class UnavailableAudioConnector : IAudioConnector
{
    public bool IsAvailable(Device device) => false;
    public Task<bool> ConnectAsync(Device device, CancellationToken ct) => Task.FromResult(false);
    public Task<bool> DisconnectAsync(Device device, CancellationToken ct) => Task.FromResult(false);
}
internal sealed class UnavailableRadioControl : IRadioControl
{
    public RadioStatus Status => RadioStatus.Unknown;
    public bool CanSetState => false;
    public event EventHandler? StatusChanged { add { } remove { } }
    public Task<bool> SetStateAsync(bool on, CancellationToken ct) => Task.FromResult(false);
}
internal sealed class NullNotifier : INotifier
{
    public void LowBattery(string deviceName, int percent, bool critical) { }
}
