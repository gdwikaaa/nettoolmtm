# NetSwitch.Ping

**Tanggung jawab:** Ping sekali, terus-menerus (seperti `ping -t`), dan beberapa host paralel — pakai `System.Net.NetworkInformation.Ping`, bukan `ping.exe`.
Tidak butuh admin, tidak mengubah apa pun.

| | |
|---|---|
| Tag log | `PING` |
| Prefix error code | `PING-` |
| Dikerjakan di | M3 |
| HealthCheck | `PingHealthCheck`: ping 127.0.0.1 berhasil? |

## Interface (`IPingService`, implementasi `PingService`)
| Method | Fungsi |
|---|---|
| `PingOnceAsync(host, timeoutMs, ct)` | Satu ping → `PingResult` |
| `PingContinuousAsync(host, intervalMs, timeoutMs, ct)` | `IAsyncEnumerable<PingResult>`: satu hasil per interval sampai dibatalkan. Pakai `await foreach`. |
| `PingManyAsync(hosts, timeoutMs, ct)` | Semua host diping bersamaan (dipakai setelah apply di M7) |

Tidak pernah melempar exception: masalah dikembalikan sebagai `PingResult.Status = Error` + `ErrorMessage`.
`PingStatistics`: sent / received / loss % / min / avg / max — hanya menyimpan total, jadi memori tetap stabil saat ping lama.

Default seperti `ping.exe`: payload 32 byte, TTL 128 (bisa diubah lewat constructor `PingService`).

## Status
| `PingStatus` | Arti |
|---|---|
| `Success` | Ada balasan (RTT, TTL terisi) |
| `TimedOut` | Tidak ada balasan dalam timeout |
| `Unreachable` | Host/network tidak terjangkau (lihat `ReplyAddress` — sering dari IP sendiri atau router) |
| `Error` | Host tidak valid, DNS gagal, dibatalkan, atau status ICMP lain |

## Error code
| Kode | Arti |
|---|---|
| `PING-001` | Host bukan IP/hostname yang valid |
| `PING-002` | Hostname tidak ditemukan (DNS) |

## Log
Hanya start/stop + ringkasan (bukan setiap balasan, agar log tidak penuh saat ping kontinu):
```
[PING] Continuous ping '192.168.1.1' started (interval 1000 ms, timeout 1000 ms)
[PING] Ping '192.168.1.1' summary: Terkirim 10 · Diterima 10 · Hilang 0 (0%) · Min 1 ms · Avg 1 ms · Max 3 ms
```

## Cara test manual
1. MainForm → **Ping…** → host otomatis = gateway adapter terpilih → **Start** → 4 balasan + statistik.
2. Centang **Terus-menerus** → Start → geser/resize jendela selama berjalan (tidak boleh freeze) → **Stop** → berhenti ≤ 1 detik.
3. Host `10.44.77.300` → pesan `[PING-001]`. Host `abc.invalid` → baris merah `[PING-002]`.
4. Buka 2 jendela Ping ke host berbeda sekaligus → keduanya jalan bersamaan.

Unit test: `tests/NetSwitch.Ping.Tests` (ping asli ke 127.0.0.1 dan alamat dokumentasi 192.0.2.x).
