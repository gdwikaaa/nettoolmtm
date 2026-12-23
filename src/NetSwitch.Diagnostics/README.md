# NetSwitch.Diagnostics

**Tanggung jawab:** Jalankan semua `IHealthCheck` dan buat laporan yang bisa dicopy.

| | |
|---|---|
| Tag log | `DIAG` |
| Prefix error code | — |
| Dikerjakan di | M8 |
| HealthCheck | `AppHealthCheck` (tag `CORE`): berjalan sebagai Administrator? versi app dan Windows |

## Interface
`IDiagnosticsService.RunAsync(ct)` (di Core) → `DiagnosticsReport(Results, Text)`. Implementasi: `DiagnosticsService`.

- Semua cek berjalan bersamaan; urutan hasil mengikuti daftar di `Program.cs`.
- Cek yang crash menjadi baris error; cek lain tetap jalan.
- Tidak mengubah jaringan.
- Laporan memuat 50 entri log terakhir (`LogTail` di Common), diambil **sebelum** cek dimulai supaya log dari cek itu sendiri
  tidak menutupi masalah aslinya. Script PowerShell yang sukses diringkas menjadi satu baris.
- Laporan memuat IP, VLAN, dan nama adapter. Perhatikan sebelum menempelkannya di tempat umum.

## Menambah cek baru
Buat class `IHealthCheck` di modulnya, lalu tambahkan ke daftar di `Program.cs`. Nama tampilannya ada di `DiagnosticsController.ModuleTitles`.

## Error code
Tidak punya kode sendiri; `AppHealthCheck` memakai `APP-001`.

## Cara test manual
1. **Bantuan → Diagnostik…** → semua modul muncul dalam beberapa detik, jendela tidak freeze.
2. Klik baris → detail muncul di bawah.
3. **Copy laporan** → tempel di Notepad.
4. **Bantuan → Buka folder log** → folder log terbuka.

Unit test: `tests/NetSwitch.Diagnostics.Tests`.
