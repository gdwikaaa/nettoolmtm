# NetSwitch.Shell

**Tanggung jawab:** Menjalankan script PowerShell dengan aman: escape nilai user, timeout, dan log setiap perintah.

| | |
|---|---|
| Tag log | `PS` |
| Prefix error code | `PS-` |
| Dikerjakan di | M2 |
| HealthCheck | `ShellHealthCheck`: powershell.exe bisa jalan? `FullLanguage`? modul NetTCPIP/NetAdapter/DnsClient ada? |

## Interface
```csharp
interface IPowerShellRunner {
    Task<Result<PowerShellResult>> RunAsync(string script, TimeSpan? timeout = null, CancellationToken ct = default);
}
record PowerShellResult(string StdOut, string StdErr, int ExitCode, TimeSpan Duration);
```
`AdapterScript.Find(alias)`: potongan script untuk mencari adapter dengan nama persis (dipakai IpConfig dan Vlan).

Implementasi: `PowerShellRunner` (default timeout 30 s). Interface ada di modul ini (bukan Core) karena hanya dipakai Adapters/IpConfig/Vlan.

## Cara kerja
- `powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand <base64>` → tidak ada masalah tanda kutip di command line.
- Script dibungkus: `$ErrorActionPreference='Stop'`, progress dimatikan, output UTF-8, lalu `try { script } catch { pesan ke stderr; exit 1 }`.
- **Nilai dari user wajib lewat `PowerShellEscape.Quote(value)`** → `'...'` dengan `'` (dan smart quote ‘ ’ ‚ ‛) digandakan. Di dalam `'...'` PowerShell tidak mengeksekusi apa pun.

```csharp
string script = $"Get-NetAdapter -Name {PowerShellEscape.Quote(alias)}";   // benar
string script = $"Get-NetAdapter -Name '{alias}'";                          // SALAH — jangan
```

## Error code
| Kode | Arti |
|---|---|
| `PS-001` | powershell.exe tidak bisa dijalankan |
| `PS-002` | Timeout — proses dihentikan |
| `PS-003` | Script/cmdlet gagal (exit code ≠ 0); pesan = baris pertama stderr, detail = stderr lengkap |
| `PS-004` | Dibatalkan oleh pemanggil (CancellationToken) |

## Troubleshoot
Setiap script tercatat lengkap di log:
```
... [INFO ] [PS] Run (timeout 30.00s):
<script lengkap>
... [INFO ] [PS] OK in 0.85s
```
Copy script dari log → buka PowerShell **Run as Administrator** → paste → lihat error aslinya.

## Cara test manual
Unit + integration test: `tests/NetSwitch.Shell.Tests` (menjalankan powershell.exe asli, hanya perintah baca).
