using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace BluetoothExtension;

internal sealed partial class RenamePage : DynamicListPage
{
    private readonly DeviceStore _store;
    private readonly Device _device;
    private string _text = "";
    internal RenamePage(DeviceStore store, Device device)
    {
        _store = store; _device = device; Name = "Rename…"; Title = "Rename " + device.Name;
        PlaceholderText = "Type an alias, or leave empty to reset";
    }
    public override void UpdateSearchText(string oldSearch, string newSearch) { _text = newSearch; RaiseItemsChanged(); }
    public override IListItem[] GetItems()
    {
        var text = _text.Trim();
        if (text.Length > 0) return new IListItem[] { new ListItem(new RenameCommand(_store, _device, text)) { Title = $"Rename to \"{text}\"" } };
        return _store.HasAlias(_device)
            ? new IListItem[] { new ListItem(new RenameCommand(_store, _device, null)) { Title = "Reset to Windows name" } }
            : new IListItem[] { new ListItem(new NoOpCommand { Name = "Enter an alias" }) { Title = "Type a name to rename this device" } };
    }
}
internal sealed partial class RenameCommand : InvokableCommand
{
    private readonly DeviceStore _store;
    private readonly Device _device;
    private readonly string? _text;
    internal RenameCommand(DeviceStore store, Device device, string? text) { _store = store; _device = device; _text = text; Name = "Rename"; }
    public override ICommandResult Invoke()
    {
        try { _store.SetAlias(_device, _text); return CommandResult.GoBack(); }
        catch (Exception) { return DeviceCommandResults.Toast("Could not save device name", CommandResult.KeepOpen()); }
    }
}
