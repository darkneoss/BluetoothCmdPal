using System.Globalization;
using System.IO;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace BluetoothExtension;

internal sealed partial class SettingsManager : JsonSettingsManager
{
    // NumberSetting is absent from the pinned 0.11 SDK; use the specified fallback.
    private readonly ChoiceSetSetting _threshold = new("low_battery_threshold", "Low battery threshold",
        "Notify when a connected device reaches this percentage",
        [new("5%", "5"), new("10%", "10"), new("15%", "15"), new("20%", "20"), new("25%", "25"), new("30%", "30")]);
    private readonly ToggleSetting _notify = new("notify_low_battery", "Low battery notifications", "Includes critical battery at 5%", true);
    internal static string DirectoryPath => Utilities.BaseSettingsPath("BluetoothExtension");
    public int Threshold => int.TryParse(_threshold.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
        && value is 5 or 10 or 15 or 20 or 25 or 30 ? value : 15;
    public bool NotifyLowBattery => _notify.Value;
    public SettingsManager()
    {
        Directory.CreateDirectory(DirectoryPath);
        FilePath = Path.Combine(DirectoryPath, "settings.json");
        _threshold.Value = "15";
        Settings.Add(_threshold); Settings.Add(_notify);
        LoadSettings();
        Settings.SettingsChanged += (_, _) => SaveSettings();
    }
}
