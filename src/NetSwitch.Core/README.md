# NetSwitch.Core

**Tanggung jawab:** Model data, `Result<T>`, `AppError`, daftar error code, dan semua interface antar modul. Tanpa dependensi Windows dan tanpa referensi ke modul lain.

| | |
|---|---|
| Tag log | `CORE` |
| Prefix error code | — (Core hanya *mendaftarkan* semua kode) |
| Dikerjakan di | M1 |

## Isi
| Folder / file | Isi |
|---|---|
| `Result.cs` | `Result<T>(Ok, Value, Error)` + `Result<T>.Success(...)` / `Result<T>.Failure(...)` |
| `Errors/AppError.cs` | `AppError(Code, Message, Detail)`; `ToString()` → `[VLAN-001] pesan` |
| `Errors/ErrorCodes.cs` | **Semua** error code, dikelompokkan per modul (`ErrorCodes.Vlan.NotSupported`) |
| `Models/` | `NetworkTemplate`, `AdapterInfo`, `VlanCapability`, `PingResult`, `HealthResult`, `ValidationError` |
| `Logging/` | `IAppLogger` + extension `Info/Warn/Error/Debug`, `LogTags`, `NullAppLogger` (untuk test) |
| `Interfaces/IServices.cs` | `IAdapterService`, `IIpConfigService`, `IVlanService`, `ITemplateRepository`, `ISnapshotService`, `IPingService`, `ITemplateValidator`, `IHealthCheck` |

## Aturan
- Menambah error code: tambahkan konstanta di `ErrorCodes.cs` **dan** di README modul pemiliknya.
- `NetworkTemplate` sengaja tidak menyimpan nama adapter (beda per mesin).

## Error code
Lihat `Errors/ErrorCodes.cs` dan README tiap modul.
