# NetSwitch.Templates

**Tanggung jawab:** Load/save `templates.json` (atomic + backup), template contoh, import/export.

| | |
|---|---|
| Tag log | `TPL` |
| Prefix error code | `TPL-` |
| Dikerjakan di | M6 |
| HealthCheck | `TemplatesHealthCheck`: file terbaca? semua template valid? |

## Interface
`ITemplateRepository` (di Core), implementasi `TemplateRepository`:

| Method | Fungsi |
|---|---|
| `LoadAsync()` | Baca semua template. Pertama kali jalan: buat 3 template contoh |
| `SaveAsync(templates)` | Simpan semua template |
| `ExportAsync(path, templates)` / `ImportAsync(path)` | File JSON lain, untuk berbagi. Belum ada tombolnya di UI |

## File di folder `data\`
| File | Isi |
|---|---|
| `templates.json` | Template saat ini. Boleh diedit manual saat NetSwitch tertutup |
| `templates.bak.json` | Versi sebelum penyimpanan terakhir |
| `templates.corrupt-<waktu>.json` | File rusak yang diganti backup; tidak pernah dihapus otomatis |

- **Simpan:** tulis ke `.tmp` → salin file lama ke `.bak.json` → ganti. Mati listrik di tengah jalan tidak merusak file.
- **File rusak/hilang:** backup dipulihkan otomatis (baris `WARN` di log).
- **File terkunci atau dari versi lebih baru:** hanya error, file tidak disentuh.
- `schemaVersion` sekarang 1. Migrasi ditambahkan di `ReadAsync` saat versi 2 dibuat.

## Error code
| Kode | Arti |
|---|---|
| `TPL-001` | File rusak dan tidak ada backup yang bisa dipakai |
| `TPL-002` | Gagal simpan |
| `TPL-003` | File dibuat NetSwitch versi lebih baru |
| `TPL-004` | File tidak bisa dibuka (terkunci / tanpa izin) |

## Cara test manual
1. Buka NetSwitch → 3 template contoh muncul.
2. **+ Baru** → Simpan tanpa isi → ikon merah. Isi benar → Simpan → muncul di daftar.
3. Edit (atau double-click), Duplikat, Hapus → tutup dan buka lagi → perubahan tetap ada.
4. Tutup NetSwitch, rusak `data\templates.json` → buka lagi → versi backup muncul, log berisi `WARN [TPL]`.

Unit test: `tests/NetSwitch.Templates.Tests`; logika daftar dan editor: `tests/NetSwitch.App.Tests`.
