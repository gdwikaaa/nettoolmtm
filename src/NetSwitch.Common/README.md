# NetSwitch.Common

**Tanggung jawab:** Logger file, lokasi data portable (`AppPaths`), dan helper IPv4/subnet.

| | |
|---|---|
| Tag log | `LOG` |
| Prefix error code | — |
| Dikerjakan di | M1 |
| HealthCheck | `LogHealthCheck`: folder log bisa ditulis? data portable atau %APPDATA%? |

## Isi
| Class | Fungsi |
|---|---|
| `AppPaths` | `DataDirectory` = `data\` di sebelah .exe jika bisa ditulis, selain itu `%APPDATA%\NetSwitch\`. Turunannya: `LogsDirectory`, `SnapshotsDirectory`, `TemplatesFile`, `SettingsFile`. |
| `Logging/FileLogger` | Implementasi `IAppLogger`. Satu file per hari `logs\yyyy-MM-dd.log`, thread-safe, tidak pernah melempar exception. Event `LineWritten` untuk panel log di UI. `DeleteOldLogs(30)`. |
| `Logging/LogTail` | Membaca entri log terakhir untuk laporan Diagnostik; script PowerShell yang sukses diringkas. |
| `Settings/SettingsStore` | `settings.json` per mesin (`LastAdapterAlias`, `ShowAllAdapters`). File hilang/rusak → default + log WARN. Simpan atomic (`.tmp` → replace). |
| `Net/IpHelper` | `TryParseIPv4` (ketat), `PrefixToMask`, `TryMaskToPrefix`, `IsSameSubnet`, `IsNetworkOrBroadcast`, `IsUsableHost`, `IsValidHost` |

Format log:
```
2026-12-09 10:15:02.123 [INFO ] [VLAN] Set VlanID 69 on 'Ethernet' OK (3.2s)
```

## Error code
Tidak ada.

## Cara test manual
1. Jalankan `NetSwitch.exe` → buka `data\logs\<tanggal hari ini>.log` di sebelah .exe → ada baris `[UI] NetSwitch ... started`.
2. Copy folder app ke lokasi read-only (atau jalankan dari folder yang tidak bisa ditulis) → log pindah ke `%APPDATA%\NetSwitch\logs\`.

Unit test: `tests/NetSwitch.Common.Tests`.
