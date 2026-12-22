# NetSwitch.Snapshot

**Tanggung jawab:** Simpan konfigurasi adapter sebelum apply, untuk rollback.

| | |
|---|---|
| Tag log | `SNAP` |
| Prefix error code | `SNAP-` |
| Dikerjakan di | M7 |
| HealthCheck | `SnapshotHealthCheck`: folder snapshot bisa ditulis? |

## Interface
`ISnapshotService` (di Core), implementasi `SnapshotService`:

| Method | Fungsi |
|---|---|
| `SaveAsync(adapterInfo)` | Tulis `data\snapshots\<alias>_<waktu>.json`, sisakan 20 terbaru per adapter |
| `LoadLatestAsync(alias)` | Snapshot terbaru; file rusak dilewati dan yang lebih lama dipakai |

Karakter yang tidak boleh ada di nama file diganti `_`. Karena itu nama adapter di **isi** file yang menentukan, bukan nama file.

## Error code
| Kode | Arti |
|---|---|
| `SNAP-001` | Belum ada snapshot untuk adapter itu |
| `SNAP-002` | Gagal menyimpan; apply dibatalkan sebelum mengubah apa pun |

## Cara test manual
Apply template → file baru muncul di `data\snapshots\` berisi IP, DNS, dan VLAN lama.

Unit test: `tests/NetSwitch.Snapshot.Tests`.
