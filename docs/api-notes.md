# Notas de APIs de Windows y del SDK

Lo verificado con BtSpike (`spikes/BtSpike`) en una PC con Windows 11 y dispositivos reales, y en la máquina de build
(Windows 10). Las decisiones van marcadas como **DECISIÓN**. Lo del SDK de Command Palette y la Dock que ya se verificó
en TodoistCmdPal (WrappedDockItem, GetDockBands, ids, ancho del texto) no se repite aquí.

## Batería (verificado 2026-11-30)

- **La clave PnP `{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2` existe y funciona**, aunque no está en la documentación de
  Microsoft. Viene como `DEVPROP_TYPE_BYTE` (0x3) en un devnode **del mismo contenedor** que el dispositivo:
  - audífonos clásicos (CoD 4/6): en el nodo `BTHENUM\{0000111e-…}` ("Hands-Free AG");
  - mouse BLE (HID over GATT): en el nodo `BTHLE\Dev_…`.
  - Se lee en ~60 ms por contenedor, sin tocar el radio.
- **GATT 0x180F / 0x2A19 también responde en un mouse HID-over-GATT**: no lo bloquea el driver HID. Con caché ~190 ms;
  sin caché ~1 s.
- **DECISIÓN:** el lector va primero por la clave PnP (WinRT `DeviceInformation.Properties` y, si falta,
  `CM_Get_DevNode_PropertyW` con `LibraryImport`) y usa GATT con caché solo como respaldo, y solo en endpoints LE
  conectados. Con varios nodos, la menor. Confirmado en Windows 11 con la extensión 0.1.1.0: la Dock y la lista muestran
  la batería de los dos dispositivos.

## Tipo de dispositivo

- `System.Devices.Aep.Bluetooth.Cod.Major` / `.Minor` (UInt16) para clásicos y `…Le.Appearance` para BLE. No existe
  una propiedad `…Bluetooth.Cod` agregada.

## Audio (parcial)

- Los filtros KS de un headset clásico se encuentran como en ToothTray: A2DP en `{2}.\\?\bthenum#{0000110b-…}` y manos
  libres en `{2}.\\?\bthhfenum#bthhfpaudio#…`. Los dos aceptan `KSPROPSETID_BtAudio` con `BASICSUPPORT` para
  ONESHOT_RECONNECT (0) y ONESHOT_DISCONNECT (1) **sin administrador**.
- **Falta:** probar el envío real (GET) y desde el paquete.

## Radio y avisos (parcial)

- `Radio.RequestAccessAsync()` → `Allowed` desde un proceso sin administrador y sin paquete.
- `ToastNotificationManager.CreateToastNotifier()` sin paquete falla con `0x80070490` (esperado: necesita identidad).
- **Falta:** las dos pruebas desde el paquete.

## Empaquetado

- Un `appExecutionAlias` de consola exige `desktop4:SupportsMultipleInstances="true"` en `Application`; sin eso
  MakeAppx falla con 80080204.
- `NumberSetting` no existe en el Toolkit 0.11.260520004 (commit de PowerToys `4f0f614f`): el umbral es una lista.
