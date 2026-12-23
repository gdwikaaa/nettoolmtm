# NetSwitch.App

**Tanggung jawab:** WinForms (Forms + Controllers). `Program.cs` = satu-satunya tempat menyambungkan implementasi ke interface.

| | |
|---|---|
| Tag log | `UI` |
| Prefix error code | `APP-` |
| Dikerjakan di | M0–M9 |

## Struktur
| File | Fungsi |
|---|---|
| `Program.cs` | Startup: `AppPaths`, `FileLogger`, hapus log > 30 hari, cek admin, log exception tak terduga, buka `MainForm` |
| `app.manifest` | `requireAdministrator` → UAC; target Windows 10/11 |
| `Forms/XxxForm.cs` | Konstruktor + event handler tipis (panggil Controller) |
| `Forms/XxxForm.Layout.cs` | Membuat & menata kontrol (`TableLayoutPanel`), tanpa logika |
| `Controllers/MainController.cs` | Muat adapter, auto-pilih, simpan pilihan ke settings, format teks tampilan |
| `Forms/MainForm.cs` | Dropdown adapter + Refresh + "Tampilkan semua" + Ping…, status, konfigurasi saat ini, panel log live |
| `Controllers/ApplyController.cs` | APPLY / Kembali ke DHCP / Rollback: ubah hasil menjadi pesan, tentukan tawaran rollback |
| `Forms/DiagnosticsForm.cs` | Menu Bantuan → Diagnostik: status tiap modul, detail, Copy laporan |
| `Controllers/DiagnosticsController.cs` | Jalankan cek, teks status dan ringkasan |
| `Forms/TemplatePanel.cs` | Daftar template + cari/grup + detail + Baru/Edit/Duplikat/Hapus (UserControl di dalam MainForm) |
| `Controllers/TemplateController.cs` | Muat, saring, simpan, hapus, duplikat template |
| `Forms/TemplateEditorForm.cs` | Buat/edit template, ikon merah di isian salah |
| `Controllers/TemplateEditorController.cs` | Ubah isian form menjadi `NetworkTemplate`, validasi, simpan |
| `Forms/IpTestForm.cs` | Jendela "Uji IP/VLAN…" (M4/M5): set VLAN / static / DNS / DHCP manual pada adapter terpilih, dengan konfirmasi |
| `Controllers/IpTestController.cs` | Validasi input lalu panggil `IIpConfigService` / `IVlanService` |
| `Controllers/PingController.cs` | Start/Stop ping, statistik, teks status. Satu controller per jendela Ping |
| `Forms/PingForm.cs` | Host, jumlah / terus-menerus, timeout, tabel hasil (maks 1000 baris), statistik |

## Error code
| Kode | Arti |
|---|---|
| `APP-001` | Aplikasi tidak berjalan sebagai Administrator |

## Cara test manual
1. Double-click `NetSwitch.exe` → UAC muncul → Yes → jendela menampilkan "Administrator: Ya ✓" dan "Folder data: …".
2. Buka `data\logs\<hari ini>.log` → ada baris `[UI] NetSwitch … started` dan `[UI] NetSwitch closed.` setelah jendela ditutup.
3. Error tak terduga di UI → muncul pesan berisi path log, detail tercatat dengan level `ERROR`.
