# Verification evidence

## 1.0.0.0 (2026-12-04)

Automated, on a Windows 10 build machine with the .NET 10 SDK:

- Debug x64: 0 warnings, 0 errors. `dotnet test`: 76/76 passed.
- Smoke test: `BluetoothExtension.exe -RegisterProcessAsComServer` stays alive for 5 s with no errors.
- Release x64 and ARM64 build with 0 errors. The packaged manifest declares only `runFullTrust` and `bluetooth`,
  with `Resource Language="en-US"`.

Manual, on Windows 11 with PowerToys Command Palette (checklist in [scripts/PRUEBA.md](scripts/PRUEBA.md)):

- A classic Bluetooth headset and a Bluetooth LE mouse appear as connected with their battery percentage,
  in the device list and in the Dock band.
- **Send test notification** shows a Windows notification; clicking it opens Bluetooth settings.

Not covered by an automated test: a real low-battery crossing (the alert logic is unit-tested with fake readings).
