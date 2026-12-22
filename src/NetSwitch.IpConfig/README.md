# NetSwitch.IpConfig

**Tanggung jawab:** Set IP static / DHCP dan DNS.

| | |
|---|---|
| Tag log | `NET` |
| Prefix error code | `NET-` |
| Dikerjakan di | M4 |
| HealthCheck | `IpConfigHealthCheck`: cmdlet yang dibutuhkan ada? service "DHCP Client" berjalan? |

## Interface
`IIpConfigService` (di Core):

| Method | Fungsi |
|---|---|
| `SetStaticAsync(alias, ip, prefix, gateway)` | Ganti IP + gateway. Gateway kosong = tanpa gateway. DNS tidak disentuh |
| `SetDhcpAsync(alias)` | Hapus gateway static → DHCP aktif → DNS otomatis |
| `SetDnsAsync(alias, dns1, dns2)` | Keduanya kosong = otomatis |

| Class | Fungsi |
|---|---|
| `IpConfigService` | Implementasi utama (cmdlet PowerShell) |
| `NetshIpConfigService` | Cadangan (`netsh`, seperti script .bat lama) |
| `FallbackIpConfigService` | Coba utama; jika `NET-001`/`NET-002`, coba netsh. Ini yang dipakai `Program.cs` |
| `IpConfigInput` | Cek input **sebelum** script jalan, karena script menghapus IP lama dulu |
| `IpConfigScript` | Bagian bersama: cari adapter, jalankan, terjemahkan error |

## Perintah PowerShell
Adapter dicari dengan nama persis (`Get-NetAdapter | Where-Object Name -eq ...`), lalu semua perintah memakai `-InterfaceIndex`.
`-InterfaceAlias` tidak dipakai karena menerima wildcard: nama berisi `[ ]` atau `*` bisa salah sasaran.

- **Static:** `Set-NetIPInterface -Dhcp Disabled` → `Remove-NetIPAddress` → `Remove-NetRoute 0.0.0.0/0` → `New-NetIPAddress`.
- **DHCP:** `Remove-NetRoute 0.0.0.0/0` → `Set-NetIPInterface -Dhcp Enabled`. Dilewati jika DHCP sudah aktif, supaya gateway dari DHCP tidak ikut terhapus.
- **DNS:** `Set-DnsClientServerAddress -ServerAddresses` / `-ResetServerAddresses`.

Penghapusan dilakukan di ActiveStore (sekarang) dan PersistentStore (setelah reboot).

## Error code
| Kode | Arti |
|---|---|
| `NET-001` | Gagal set IP / DHCP |
| `NET-002` | Gagal set DNS |
| `NET-003` | Input tidak valid; tidak ada perintah yang dijalankan |
| `NET-004` | Interface IPv4 belum ada: adapter sedang restart atau dinonaktifkan |
| `ADP-001` | Adapter dengan nama itu tidak ada |

Timeout/batal/gagal start diteruskan apa adanya (`PS-xxx`).

## Batasan
Jika gagal di tengah `SetStaticAsync` dan netsh juga gagal, adapter bisa tanpa IP. APPLY punya rollback; jendela **Uji IP/VLAN** tidak membuat snapshot:
untuk jendela itu, konfigurasi lama tercatat di log (tag `UI`, baris "IP test on ...").

## Cara test manual
**Catat dulu konfigurasi sekarang (`ipconfig /all`). Jangan lakukan lewat remote desktop.**
1. Buka NetSwitch → pilih adapter → **Uji IP…**
2. IP `10.44.77.201`, prefix 24, gateway kosong → **Set IP static** → `ipconfig /all`: IP benar, tanpa gateway.
3. IP + gateway kantor → **Set IP static**; lalu 2 DNS → **Set DNS** → ping gateway.
4. **Kembali ke DHCP** → gateway lama hilang, DNS otomatis.
5. Ulangi langkah 2 dengan kabel dicabut (cek log: apakah fallback netsh terpakai).
6. Reboot setelah langkah 3 dan setelah langkah 4 → konfigurasi tetap.

Unit test: `tests/NetSwitch.IpConfig.Tests` (tidak pernah mengubah jaringan).
