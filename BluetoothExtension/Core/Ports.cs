using System;
using System.Threading;
using System.Threading.Tasks;

namespace BluetoothExtension;

public interface IDeviceSink
{
    void Upsert(int generation, EndpointState endpoint);
    void Remove(int generation, string endpointId);
    void EnumerationCompleted(int generation);
    void Stopped(int generation, bool unexpected);
}
public interface IDeviceSource { void Start(int generation, IDeviceSink sink); void Stop(); }
public interface IBatteryReader { Task<int?> ReadAsync(Device device, CancellationToken ct); }
public interface IAudioConnector
{
    bool IsAvailable(Device device);
    Task<bool> ConnectAsync(Device device, CancellationToken ct);
    Task<bool> DisconnectAsync(Device device, CancellationToken ct);
}
public enum RadioStatus { On, Off, NoAdapter, Unknown }
public interface IRadioControl
{
    RadioStatus Status { get; }
    bool CanSetState { get; }
    event EventHandler? StatusChanged;
    Task<bool> SetStateAsync(bool on, CancellationToken ct);
}
public interface INotifier { void LowBattery(string deviceName, int percent, bool critical); }
