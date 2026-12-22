# NetSwitch.Vlan

**Tanggung jawab:** Deteksi keyword VLAN per adapter, get/set VLAN, tunggu adapter siap dipakai.

| | |
|---|---|
| Tag log | `VLAN` |
| Prefix error code | `VLAN-` |
| Dikerjakan di | M5 |
| HealthCheck | `VlanHealthCheck`: adapter LAN mana yang mendukung VLAN, lewat keyword apa? |

## Interface
`IVlanService` (di Core):

| Method | Fungsi |
|---|---|
| `GetCapabilityAsync(alias)` | Didukung? keyword? batas nilai? nilai sekarang? (baca saja) |
| `SetVlanAsync(alias, vlanId)` | Set VLAN lalu tunggu adapter siap. 0 = tanpa tag. Nilai sama → dilewati, adapter tidak restart |

| Class | Fungsi |
|---|---|
| `VlanService` | Menjalankan script dan menerjemahkan error |
| `VlanPropertyDetector` | Memilih properti VLAN dari daftar properti driver (logika murni, mudah di-test) |

## Deteksi keyword
VLAN adalah setting **driver**, dan namanya beda per driver.
1. Keyword yang dikenal: `VlanID`, `RegVlanid`.
2. Jika tidak ada: nama mengandung "vlan" + "id" dan nilainya angka dengan maksimum ≥ 4094.
3. `*PriorityVLANTag` diabaikan (opsi on/off, bukan ID). Properti tanpa DisplayName juga diabaikan.

| NIC yang terbukti | Keyword |
|---|---|
| Realtek PCIe GbE (driver 1168.x) | `RegVlanid` |
| Realtek Gaming 2.5GbE (driver 10.79) | `RegVlanid` |

NIC baru: jalankan `tools/nic-check`. Jika deteksi gagal, tambahkan keyword di `VlanPropertyDetector.KnownKeywords` + test.

## Perintah PowerShell
1. `Get-NetAdapterAdvancedProperty -AllProperties`, disaring dengan nama adapter persis (`-Name` menerima wildcard).
2. `Set-NetAdapterAdvancedProperty -RegistryValue N` → adapter restart otomatis.
3. Baca ulang; nilai beda → `VLAN-002`.
4. Tunggu maks. 15 detik sampai `Status = Up` **dan** interface IPv4 ada, dua kali berturut-turut.
   Interface IPv4 hilang sementara saat adapter restart; set IP pada saat itu gagal (`NET-004`).

`Set-NetAdapter -VlanID` (cadangan di PLAN) belum dipakai: belum ada NIC yang membutuhkannya.

## Error code
| Kode | Arti |
|---|---|
| `VLAN-001` | Driver tidak mendukung VLAN |
| `VLAN-002` | Gagal set VLAN |
| `VLAN-003` | VLAN sudah diganti, tetapi adapter belum siap setelah 15 detik (kabel/port switch) |
| `VLAN-004` | VLAN ID di luar batas driver |
| `VLAN-005` | Data VLAN tidak bisa dibaca |
| `ADP-001` | Adapter tidak ada |

## Cara test manual
**Catat dulu VLAN dan IP sekarang. Jangan lakukan lewat remote desktop.**
1. Buka NetSwitch → baris detail menampilkan `VLAN ✓ <nilai> (<keyword>)`.
2. **Uji IP/VLAN…** → VLAN 0 → 69 → 1069 → 0 dengan **Set VLAN**. Cek di Device Manager → adapter → Advanced → VLAN ID.
3. Set nilai yang sama → langsung selesai, log berisi "skipped".
4. Cabut kabel lalu Set VLAN → `VLAN-003` setelah ± 15 detik.
5. VLAN 69 → **Kembali ke DHCP** → VLAN menjadi 0 dan DHCP aktif.
6. Kembalikan ke nilai semula.

Unit test: `tests/NetSwitch.Vlan.Tests` (tidak pernah mengubah adapter).
