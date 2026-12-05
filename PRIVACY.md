# Privacy policy: Paired Devices for Command Palette

*Last updated: 2026-12-03*

Paired Devices for Command Palette is an unofficial, open-source extension. It is not affiliated with or endorsed
by Microsoft or Bluetooth SIG.

## What the extension handles

- The names, types, connection state and battery level of the Bluetooth devices paired with your PC, read from
  Windows. They are kept in memory for display and discarded when the extension process closes.
- Aliases you type with **Rename…**, stored in `aliases.json` keyed by the device's Bluetooth address.
- Settings and low battery alert state (`settings.json`, `alerts.json`, `alerts-critical.json`), which hold
  device identifiers and whether an alert was already shown.

These files live in the package's local folder under `%LOCALAPPDATA%\Packages\<PackageFamilyName>`.

## Where data goes

Nowhere. The extension has no network capability: it does not declare `internetClient` and makes no requests.
Low battery notifications are shown locally by Windows.

## What the extension does not do

- No analytics or telemetry.
- No data sent to the developer or any third party.
- It does not pair, unpair or change any device.

## Removing your data

Uninstall the package to delete its local files. Resetting an alias removes it from `aliases.json`.
