# NetSwitch.Orchestration

**Tanggung jawab:** Alur apply lengkap dan rollback. Hanya memakai interface dari Core.

| | |
|---|---|
| Tag log | `APPLY` |
| Prefix error code | `APPLY-` |
| Dikerjakan di | M7 |
| HealthCheck | Tidak ada: modul ini tidak punya sumber daya sendiri; tiap modul yang dipakainya sudah punya |

## Interface
`IApplyOrchestrator` (di Core), implementasi `ApplyOrchestrator`: `ApplyAsync(template, alias, progress)`, `RollbackAsync(alias, progress)`.

`Result.Value` (`ApplyReport`) **juga terisi saat gagal**: `ChangesStarted = true` berarti adapter mungkin sudah berubah dan rollback masuk akal.

## Alur
| # | Langkah | Jika gagal |
|---|---|---|
| 1 | Validasi template, baca adapter + VLAN, cek dukungan VLAN | Berhenti, tidak ada yang berubah |
| 2 | Snapshot | Berhenti, tidak ada yang berubah |
| 3 | VLAN (dilewati jika sama) | Berhenti, tawarkan rollback |
| 4 | IP static / DHCP | Berhenti, tawarkan rollback |
| 5 | DNS | Berhenti, tawarkan rollback |
| 6 | Verifikasi: baca ulang, maks. 4 kali | `APPLY-001`, tawarkan rollback |
| 7 | Ping target / gateway, maks. 5 kali | Hanya peringatan, apply tetap berhasil |

- DHCP tanpa jawaban server = peringatan, bukan gagal.
- **Rollback** memakai alur yang sama dengan template dari snapshot terakhir, tetapi **tidak** membuat snapshot baru.
  Jadi rollback yang berhenti di tengah aman diulang. Rollback selalu ke kondisi sebelum apply terakhir, bukan mundur satu per satu.
- Hanya satu apply/rollback pada satu waktu (`APPLY-002`).

| Class | Fungsi |
|---|---|
| `ApplyOrchestrator` | Menjalankan alur |
| `ConfigComparer` | Membandingkan template dengan hasil baca ulang (logika murni) |
| `SnapshotTemplate` | Mengubah snapshot menjadi template sementara |

## Error code
| Kode | Arti |
|---|---|
| `APPLY-001` | Hasil tidak sesuai template; pesan menyebut bagian yang beda |
| `APPLY-002` | Apply lain masih berjalan |

Error dari modul lain diteruskan apa adanya (`VLAN-xxx`, `NET-xxx`, …).

## Cara test manual
**Jangan lewat remote desktop. Siapkan template jaringan kantor lebih dulu.**
1. Apply template static + VLAN → pesan hijau, konfigurasi "Saat ini" berubah, ping otomatis.
2. **Rollback** → IP, DNS, dan VLAN kembali seperti sebelum langkah 1.
3. **Kembali ke DHCP** → DHCP, VLAN 0.
4. Cabut kabel, apply template dengan VLAN lain → `VLAN-003`, tawaran rollback.

Unit test: `tests/NetSwitch.Orchestration.Tests` (`FakePc` = PC tiruan, tidak mengubah jaringan).
