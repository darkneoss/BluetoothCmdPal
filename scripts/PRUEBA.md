# BluetoothCmdPal Windows 11 test checklist

Record the Windows build, PowerToys version, architecture, package version, device
models, and screenshots/results. Unimplemented features remain pending until their block ships.

## Install and remove

- Run instalar.ps1 as administrator with BluetoothCmdPal.cer and the matching x64/ARM64 MSIX.
- Reload Command Palette. Confirm Bluetooth settings opens ms-settings:bluetooth.
- Confirm the package identity, English resources, placeholder artwork, and no internetClient capability.
- Run limpiar.ps1; confirm settings and the package are removed and unrelated packages/certificates remain.

## Device page and watcher (Block 2)

- First load shows Loading… until enumeration completes; no devices shows No paired devices.
- Paired classic, LE, and dual devices appear; dual endpoints share one row only with a usable ContainerId.
- Missing or empty ContainerId endpoints remain separate. Rename, pair/unpair, connect, and disconnect update rows.
- Connected section precedes Paired; battery percentages have no space before %.
- Bluetooth off and no adapter have the expected special rows; unavailable radio control opens Settings.
- Unpair while the watcher is stopped; restart retains existing rows until enumeration then prunes the unpaired row.
- Connect/disconnect an already paired classic audio device and an LE peripheral using Windows Settings;
  confirm the open page moves their rows between Connected and Paired without reopening it or reloading CmdPal.
- Rename a device in Windows; confirm Updated merges the name while preserving its connection and type.
- v1 scope (1.0.0.0): no audio connect and no radio toggle. Audio Enter opens Settings; no radio item is offered.
- Top-level context menu → **Send test notification**: a Windows notification appears; clicking it opens
  Bluetooth settings. If Windows notifications are off, a palette toast says so instead.
- Open extension Settings from the top-level context menu and each device; confirm threshold choices
  5/10/15/20/25/30%, default 15%, notifications on by default, and persistence after Reload.

## Device aliases (Block 2)

- Open Rename… from a row; type an alias and Enter. Confirm the list returns, immediately uses the alias,
  sorts by it, and still finds the row when searching either the alias or its Windows name.
- Check aliases.json stores the normalized 12-digit uppercase Bluetooth address (classic preferred over LE),
  falling back to the device key only if neither endpoint has an address. Reload and confirm the alias survives.
- Confirm Windows still displays the original name. Leave the Rename search empty and choose Reset to Windows name;
  the row reverts and aliases.json loses that key. Whitespace trims; aliases longer than 64 characters truncate.
- With real battery adapters in Block 3, confirm alias changes update the Dock menu and both low/critical notifications.

## Battery

- With the headset and mouse connected, confirm each battery percentage appears in both the device list and the Dock.
- Read connected endpoints only; a disconnected LE endpoint is never opened for GATT.
- Battery reads run after 5 seconds on connection, every 5 minutes, and on explicit refresh.
- A hanging read stops affecting the round after 10 seconds; other devices keep updating, at most two reads at once.
- Unknown/invalid readings keep the previous valid value. Disconnect shows the last seen age.
- Every device's Enter opens Bluetooth settings (audio connect is out of v1).

## Dock and alerts (Blocks 2–3)

- Pin the page; see at most four connected battery devices, lowest first, with icon and percentage only.
- No devices gives one placeholder; the device name appears in its context menu.
- Pin Bluetooth devices using Pin to Dock, Reload, and confirm the band resolves by darkneoss.bluetooth.battery.
- Open the No devices placeholder and confirm it opens the existing Bluetooth devices page; its Refresh battery
  and Open Bluetooth settings menu commands dismiss the Dock flyout and show visible feedback.
- **Lifetime check 1 (audit 15):** restart CmdPal without opening or pinning this extension; establish whether
  the provider starts and low battery alerts work while the palette stays closed. Record any host limitation.
- **Lifetime check 2 (audit 15):** click a Dock battery item and confirm the existing device list opens in a flyout.
- Dock actions dismiss; list actions keep the list open. Context actions follow the spec.
- Cross the threshold once; no repeat while hovering or reconnecting low. Charge above threshold + 5 to rearm.
- Reload CmdPal while low: persisted alert state prevents repetition. Disabled notifications still track rearming.
- Toast opens Windows Bluetooth settings. Alert icon remains visible with notifications disabled.
- Close/reload during enumeration and an unfinished battery read; no crash, late update, or lingering watcher.
- With real battery adapters in Block 3: 20% to 4% gives only critical; 14% then 5% gives low then critical.
  Critical does not repeat until above 10%, survives Reload via alerts-critical.json, and is disabled at threshold 5%.
