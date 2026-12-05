using System.Collections.Generic;
using BluetoothExtension;

namespace BluetoothExtension.Tests;

internal sealed class FakeDeviceSource : IDeviceSource
{
    internal List<int> Starts { get; } = new();
    internal int Stops { get; private set; }
    internal IDeviceSink Sink { get; private set; } = null!;
    public void Start(int generation, IDeviceSink sink) { Starts.Add(generation); Sink = sink; }
    public void Stop() { Stops++; }
}
