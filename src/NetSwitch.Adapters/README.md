# NetSwitch.Adapters

**Tanggung jawab:** Membaca daftar adapter + konfigurasi IPv4 saat ini, dan memilih adapter default secara otomatis (plug & play).

| | |
|---|---|
| Tag log | `ADP` |
| Prefix error code | `ADP-` |
| Dikerjakan di | M2 |
| HealthCheck | `AdaptersHealthCheck`: ada adapter LAN fisik (bukan Wi-Fi)? |

## Interface
`IAdapterService.GetAdaptersAsync(physicalOnly, ct)` → `Result<IReadOnlyList<AdapterInfo>>`, urut: fisik dulu, lalu yang Up, lalu nama.
Implementasi: `AdapterService` (butuh `IPowerShellRunner`).

`AdapterSelector.PickDefault(adapters, lastUsedAlias)`:
1. adapter terakhir dipakai di mesin ini (`settings.json`), jika masih ada;
2. adapter LAN fisik (bukan Wi-Fi) yang Up;
3. adapter LAN fisik mana saja;
4. adapter pertama.

## Perintah PowerShell (satu kali panggil untuk semua adapter)
`Get-NetAdapter [-Physical]`, `Get-NetIPInterface`, `Get-NetIPAddress`, `Get-NetRoute -DestinationPrefix 0.0.0.0/0`, `Get-DnsClientServerAddress`,
registry `HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\<guid>\NameServer` (kosong = DNS otomatis).
Output: `ConvertTo-Json -InputObject @($items)` → selalu array, juga jika hanya 1 adapter.

VLAN (`AdapterInfo.VlanId`) tidak diisi di sini — dibaca lewat `NetSwitch.Vlan`.

## Error code
| Kode | Arti |
|---|---|
| `ADP-001` | Adapter tidak ditemukan (dipakai `NetSwitch.IpConfig`) |
| `ADP-002` | Output PowerShell tidak bisa dibaca sebagai JSON |
Error dari PowerShell diteruskan apa adanya (`PS-xxx`).

## Cara test manual
1. Buka NetSwitch → dropdown berisi adapter LAN fisik; adapter yang terhubung terpilih otomatis.
2. Centang "Tampilkan semua" → Wi-Fi/virtual ikut muncul.
3. Pilih adapter lain → tutup → buka lagi → adapter itu terpilih lagi (`data\settings.json`).
4. Bandingkan baris "Saat ini" dengan `ipconfig /all`.

Unit test: `tests/NetSwitch.Adapters.Tests` (pakai `FakePowerShellRunner` + 1 integration test baca-saja).
