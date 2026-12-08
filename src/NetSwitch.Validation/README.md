# NetSwitch.Validation

**Tanggung jawab:** Validasi template sebelum disimpan/di-apply. Logika murni: tanpa jaringan, tanpa file.

| | |
|---|---|
| Tag log | `VAL` |
| Prefix error code | `VAL-` |
| Dikerjakan di | M1 |
| HealthCheck | `ValidationHealthCheck`: template uji yang benar harus lolos, yang salah harus ditolak |

## Interface
`ITemplateValidator.Validate(template, otherTemplates)` → `IReadOnlyList<ValidationError>` (kosong = valid).
Semua masalah dikembalikan sekaligus; `ValidationError.Field` = nama property (`"Gateway"`, …) agar form bisa menandai input yang salah.

Implementasi: `TemplateValidator`.

## Aturan
- Mode DHCP → field IP/prefix/gateway diabaikan. `DnsAuto` → DNS 1/2 diabaikan.
- Gateway & DNS boleh kosong (mis. template Ruijie tanpa gateway).
- Jika IP atau prefix salah, cek gateway-vs-subnet dilewati (hindari error ganda yang membingungkan).
- /31 dan /32 tidak punya alamat network/broadcast.

## Error code
| Kode | Field | Arti |
|---|---|---|
| `VAL-001` | Name | Nama template kosong |
| `VAL-002` | Name | Nama sudah dipakai template lain (tidak peka huruf besar/kecil) |
| `VAL-003` | Gateway | Gateway tidak satu subnet dengan IP |
| `VAL-004` | IpAddress | IP kosong (mode static) atau format salah |
| `VAL-005` | PrefixLength | Prefix di luar 1–32 |
| `VAL-006` | IpAddress | IP adalah alamat network/broadcast |
| `VAL-007` | IpAddress | IP alamat khusus: 0.x, 127.x, ≥ 224.x |
| `VAL-008` | Gateway | Format gateway salah / alamat khusus / network/broadcast |
| `VAL-009` | Gateway | Gateway sama dengan IP |
| `VAL-010` | Dns1 | DNS 1 tidak valid |
| `VAL-011` | Dns2 | DNS 2 tidak valid |
| `VAL-012` | Dns2 | DNS 2 diisi tanpa DNS 1 |
| `VAL-013` | VlanId | VLAN ID di luar 0–4094 |
| `VAL-014` | PingTargets | Ping target bukan IP/hostname valid |

## Cara test manual
Belum ada UI (template editor di M6). Unit test: `tests/NetSwitch.Validation.Tests`.
