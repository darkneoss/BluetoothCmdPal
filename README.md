# Paired Devices for Command Palette

An unofficial extension for Microsoft PowerToys Command Palette that shows your paired Bluetooth® devices
and the battery of your connected peripherals. It is not affiliated with or endorsed by Microsoft or Bluetooth SIG.

- **Bluetooth devices:** paired devices with an icon by type, connected first, with battery when the device reports it.
  Search by name; Enter opens Windows Bluetooth settings.
- **Rename…:** give a device an alias inside the extension. Windows keeps its own name; Reset restores it.
- **Dock band:** pin Bluetooth devices to the Dock to see up to four connected devices' battery, lowest first.
- **Low battery notifications:** one Windows notification when a device drops below the threshold
  (15 % by default, 5–30 % in settings) and another at 5 %. Clicking it opens Bluetooth settings.

Battery comes from Windows itself (the value Settings shows) and, for Bluetooth LE devices, from the standard
GATT Battery Service. Devices that report neither show no percentage.

## Prerequisites

- To run: Windows 11 with Microsoft PowerToys and Command Palette enabled.
- To build: .NET 10 SDK, Windows SDK **10.0.26100.0**, and Visual Studio 2022 Build Tools or VS 2026 for MSIX targets.
- To register an unsigned development build: Windows Developer Mode (admin once).

## Build and deploy

Build with the .NET SDK, not Visual Studio 2022's `msbuild.exe`.

```powershell
dotnet build BluetoothExtension.sln -p:Configuration=Debug -p:Platform=x64
dotnet test BluetoothExtension.Tests/BluetoothExtension.Tests.csproj -p:Platform=x64 --blame-hang-timeout 60s
Add-AppxPackage -Register .\BluetoothExtension\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\AppxManifest.xml
```

Use `-p:Platform=ARM64` and the matching `win-arm64` folder on ARM machines. Open Command Palette and run **Reload**.

Packages use central versions, including Command Palette SDK `0.11.260520004`. See [PRIVACY.md](PRIVACY.md),
[VERIFICATION.md](VERIFICATION.md) and [the Windows 11 test checklist](scripts/PRUEBA.md).
The icons are generated from `assets-src/icon.svg` by `python assets-src/make_icons.py`.

The Bluetooth® word mark is a registered trademark owned by Bluetooth SIG, Inc. This project uses it only to
describe compatibility.
