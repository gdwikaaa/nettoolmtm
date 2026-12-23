# NetSwitch

Aplikasi Windows untuk mengganti pengaturan jaringan sekali klik: IP, mask, gateway, DNS, dan VLAN ID, plus ping.

## Memakai
1. Copy `NetSwitch.exe` ke folder yang bisa ditulis (misalnya `C:\NetSwitch\` atau flashdisk), lalu buka. Tidak perlu install apa pun.
2. Windows meminta izin Administrator → **Yes**.
   Jika muncul "Windows protected your PC": **More info → Run anyway** (muncul karena file ini tidak ditandatangani digital).
3. Pilih adapter → pilih template → **APPLY**.

| Tombol | Fungsi |
|---|---|
| **APPLY** | Pasang template: snapshot → VLAN → IP → DNS → verifikasi → ping |
| **Kembali ke DHCP** | DHCP, DNS otomatis, VLAN 0 |
| **Rollback** | Kembali ke kondisi sebelum apply terakhir |

Koneksi terputus beberapa detik saat VLAN diganti. Jangan dipakai lewat remote desktop ke PC yang sama.

### Data
Semua data ada di folder `data\` di sebelah `NetSwitch.exe`: template, snapshot, log, pengaturan.
- **Pindah laptop dengan template:** copy `NetSwitch.exe` + `data\templates.json`.
- **Update versi:** tutup NetSwitch, ganti `NetSwitch.exe`, biarkan folder `data\`.

### Kalau ada masalah
**Bantuan → Diagnostik… → Copy laporan.** Kode error menunjukkan modulnya, misalnya `VLAN-001` = driver tidak mendukung VLAN.
Dukungan VLAN tergantung driver kartu jaringan; Wi-Fi umumnya tidak mendukung.

Butuh Windows 10/11 64-bit.

## Mengembangkan
Butuh .NET 8 SDK. Arsitektur ada di [PLAN.md](PLAN.md), aturan kerja di [CLAUDE.md](CLAUDE.md), dan tiap modul punya README di `src/`.
```
dotnet build
dotnet test
dotnet publish src/NetSwitch.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```
Hasil publish: `publish\NetSwitch.exe` (satu file). Naikkan `<Version>` di `src/NetSwitch.App/NetSwitch.App.csproj` untuk setiap rilis.
