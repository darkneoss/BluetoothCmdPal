using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace BluetoothExtension;

// Windows toast from the packaged extension process (needs package identity; fails unpackaged with 0x80070490).
// Protocol activation: a plain click would launch BluetoothExtension.exe without -RegisterProcessAsComServer,
// which exits immediately, so the click opens Bluetooth settings instead.
internal sealed class ToastNotifier : INotifier
{
    private const string Template =
        "<toast activationType=\"protocol\" launch=\"ms-settings:bluetooth\">" +
        "<visual><binding template=\"ToastGeneric\"><text/></binding></visual></toast>";

    public void LowBattery(string deviceName, int percent, bool critical) =>
        Show(critical ? $"{deviceName} battery critical: {percent}%" : $"{deviceName} battery low: {percent}%");

    internal static void Show(string message)
    {
        var xml = new XmlDocument();
        xml.LoadXml(Template);
        // A text node, not string concatenation: aliases are user-typed and may contain < or &.
        xml.GetElementsByTagName("text")[0].AppendChild(xml.CreateTextNode(message));
        ToastNotificationManager.CreateToastNotifier().Show(new ToastNotification(xml));
    }
}

internal sealed partial class TestNotificationCommand : InvokableCommand
{
    internal TestNotificationCommand() { Name = "Send test notification"; }

    public override ICommandResult Invoke()
    {
        try
        {
            ToastNotifier.Show("Bluetooth battery alerts are working");
            return CommandResult.Dismiss();
        }
        catch (System.Exception)
        {
            return CommandResult.ShowToast(new ToastArgs
            {
                Message = "Windows notifications are unavailable",
                Result = CommandResult.KeepOpen(),
            });
        }
    }
}
