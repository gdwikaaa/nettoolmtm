# PLAN.md — NetSwitch (nama sementara)

Aplikasi desktop Windows (.exe) untuk mengganti konfigurasi jaringan dengan sekali klik berdasarkan **template**:
IP address, subnet mask, gateway, DNS 1 & 2, dan VLAN ID — plus **ping tool** untuk cek koneksi ke gateway/perangkat.

Latar belakang: pekerjaan harian di ISP (setting perangkat Ruijie, pindah-pindah VLAN, IP static tanpa gateway, dsb).
Menggantikan script `.bat` yang dipakai sekarang (lihat bagian 11).

Prioritas desain: **ringan, responsif, modular, mudah di-troubleshoot.**

---

## 1. Ruang Lingkup v1 (MVP)
- Lihat daftar network adapter + konfigurasi saat ini (IP, mask, GW, DNS, VLAN, DHCP/static).
- Buat / edit / hapus / duplikat **template**.
- Apply template ke adapter terpilih dengan satu klik.
- Tombol **"Kembali ke DHCP"** — VLAN juga kembali ke 0 (VLAN dulu, lalu DHCP).
- **Ping**: sekali, terus-menerus (seperti `ping -t`), dan otomatis setelah apply.
- Validasi input sebelum apply.
- Snapshot sebelum apply + **Rollback**.
- Log per modul + menu **Diagnostik** untuk cek kesehatan tiap modul.
- Otomatis minta hak Administrator (UAC).

---

## 2. Keputusan Teknis

| Hal | Pilihan | Alasan |
|---|---|---|
| Bahasa | **C# / .NET 8** | Native Windows, ringan, `Ping` bawaan |
| UI | **WinForms** | Paling ringan & responsif; ada designer drag-and-drop di Visual Studio |
| Pola UI | Form tipis + **Controller** per layar | Logika tidak ditaruh di event handler Form → mudah di-test & di-debug |
| Perubahan jaringan | PowerShell cmdlet (NetTCPIP/NetAdapter) via `powershell.exe`, di balik interface | Sudah terbukti di .bat; bisa diganti WMI tanpa ubah UI |
| Ping | `System.Net.NetworkInformation.Ping` (async) | Bawaan .NET, tidak parsing output `ping.exe` |
| Data (template, log, snapshot) | **Portable**: folder `data\` di sebelah .exe; fallback `%APPDATA%\NetSwitch\` jika tidak bisa ditulis | Satu folder bisa dicopy ke laptop lain lengkap dengan template |
| DI | Komposisi manual di `Program.cs` (tanpa framework DI dulu) | Sederhana untuk pemula; bisa ditambah `Microsoft.Extensions.DependencyInjection` nanti |
| Elevation | `app.manifest` → `requireAdministrator` | Wajib untuk ubah IP/VLAN |
| Test | xUnit | Per modul |
| Distribusi | `dotnet publish` single-file, self-contained, win-x64 | Satu .exe, jalan tanpa install .NET |
| IDE | **VS Code** + ekstensi C# + Claude Code | Ringan. Tanpa designer WinForms → layout form ditulis di kode (`TableLayoutPanel`/`FlowLayoutPanel`) |
| Catatan .NET 8 | Dukungan resmi berakhir 10 Nov 2026 (tanpa patch keamanan) | Keputusan sadar: tetap .NET 8. Upgrade ke .NET 10 = ganti `TargetFramework`, bisa dilakukan nanti |

---

## 3. Prinsip Modular (supaya mudah troubleshoot)

1. **Satu modul = satu project (.csproj)**. Batasnya dipaksa compiler, bukan sekadar folder.
2. **Setiap modul hanya bicara lewat interface** yang didefinisikan di `NetSwitch.Core`. Modul tidak saling referensi langsung (kecuali ke Core & Common).
3. **Setiap modul punya kode error sendiri** (lihat bagian 7). Pesan error di UI selalu menyebut kode → langsung tahu modul mana yang bermasalah.
4. **Setiap modul punya kategori log sendiri** → log bisa difilter per modul.
5. **Setiap modul punya `HealthCheck`** yang dipanggil dari menu Diagnostik.
6. **Setiap modul punya folder test sendiri**.
7. **Setiap modul punya `README.md` singkat**: tanggung jawab, interface, perintah PowerShell yang dipakai, error code, cara test manual.
8. UI **tidak pernah** memanggil PowerShell/Ping/file langsung — selalu lewat service.

---

## 4. Struktur Solution

```
NetSwitch/
├─ CLAUDE.md
├─ PLAN.md
├─ NetSwitch.sln
├─ src/
│  ├─ NetSwitch.Core/              # M-CORE  model, interface, Result, error code — tanpa dependensi Windows
│  ├─ NetSwitch.Common/            # M-LOG   logging, helper IP/subnet, settings path
│  ├─ NetSwitch.Validation/        # M-VAL   validasi template (logika murni)
│  ├─ NetSwitch.Shell/             # M-PS    PowerShellRunner (eksekusi + escape + timeout)
│  ├─ NetSwitch.Adapters/          # M-ADP   baca daftar adapter & konfigurasi
│  ├─ NetSwitch.IpConfig/          # M-NET   set IP static/DHCP & DNS
│  ├─ NetSwitch.Vlan/              # M-VLAN  cek dukungan, get/set VLAN, tunggu adapter Up
│  ├─ NetSwitch.Templates/         # M-TPL   load/save templates.json, migrasi schema
│  ├─ NetSwitch.Snapshot/          # M-SNAP  simpan & restore konfigurasi sebelum apply
│  ├─ NetSwitch.Ping/              # M-PING  ping sekali / kontinu / multi-host
│  ├─ NetSwitch.Orchestration/     # M-APPLY alur apply lengkap (validasi→snapshot→VLAN→IP→DNS→verifikasi→ping)
│  ├─ NetSwitch.Diagnostics/       # M-DIAG  jalankan semua HealthCheck, export laporan
│  └─ NetSwitch.App/               # M-UI    WinForms: Forms + Controllers + Program.cs (komposisi)
│     ├─ app.manifest
│     ├─ Program.cs
│     ├─ Forms/        (MainForm, TemplateEditorForm, PingForm, DiagnosticsForm)
│     └─ Controllers/  (MainController, TemplateEditorController, PingController)
└─ tests/
   ├─ NetSwitch.Common.Tests/          # IpHelper, FileLogger, AppPaths
   ├─ NetSwitch.Shell.Tests/           # escape + powershell.exe asli (baca saja)
   ├─ NetSwitch.Adapters.Tests/        # FakePowerShellRunner + AdapterSelector
   ├─ NetSwitch.IpConfig.Tests/        # FakePowerShellRunner; tidak mengubah jaringan
   ├─ NetSwitch.Vlan.Tests/            # deteksi keyword + alur set VLAN (fake)
   ├─ NetSwitch.App.Tests/             # Controller (daftar template, editor, kembali ke DHCP)
   ├─ NetSwitch.Snapshot.Tests/
   ├─ NetSwitch.Diagnostics.Tests/
   ├─ NetSwitch.Validation.Tests/
   ├─ NetSwitch.Templates.Tests/
   ├─ NetSwitch.Ping.Tests/
   └─ NetSwitch.Orchestration.Tests/   # pakai fake service, tanpa ubah jaringan asli
```

### Peta dependensi
```
App ──► Orchestration ──► (Core interfaces saja)
App ──► Diagnostics   ──► (Core interfaces saja)
Adapters / IpConfig / Vlan ──► Shell ──► Core, Common
Templates / Snapshot / Ping / Validation ──► Core, Common
App (Program.cs) adalah SATU-SATUNYA tempat yang menyambungkan implementasi ke interface.
```

---

## 5. Model Data (di NetSwitch.Core)

```csharp
public sealed record NetworkTemplate
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public string? Group { get; init; }            // "Ruijie", "Kantor", "Lab"
    public string? Description { get; init; }
    public bool UseDhcp { get; init; }
    public string? IpAddress { get; init; }
    public int PrefixLength { get; init; } = 24;    // UI tampilkan juga sebagai 255.255.255.0
    public string? Gateway { get; init; }           // kosong = tanpa gateway
    public bool DnsAuto { get; init; }
    public string? Dns1 { get; init; }
    public string? Dns2 { get; init; }
    public int VlanId { get; init; } = 0;           // 0 = tanpa tag
    public List<string> PingTargets { get; init; } = new();  // mis. ["10.44.77.200"]; kosong = ping gateway
    public bool PingAfterApply { get; init; } = true;
    public int SortOrder { get; init; }
}

public sealed record Result<T>(bool Ok, T? Value, AppError? Error);
public sealed record AppError(string Code, string Message, string? Detail = null); // Code mis. "VLAN-002"
```

Contoh `templates.json`:
```json
{
  "schemaVersion": 1,
  "templates": [
    { "name": "Kantor - LAN", "ipAddress": "192.168.1.101", "prefixLength": 24,
      "gateway": "192.168.1.1", "dns1": "8.8.8.8", "dns2": "1.1.1.1", "vlanId": 0 },
    { "name": "VLAN 1069", "ipAddress": "192.168.69.100", "prefixLength": 24,
      "gateway": "192.168.69.1", "dns1": "8.8.8.8", "dns2": "1.1.1.1", "vlanId": 1069 },
    { "name": "Ruijie default", "group": "Ruijie", "ipAddress": "10.44.77.201", "prefixLength": 24,
      "gateway": null, "vlanId": 0, "pingTargets": ["10.44.77.200"] }
  ]
}
```

---

## 6. Detail Modul

### M-CORE — NetSwitch.Core
Model, `Result<T>`, `AppError`, daftar error code (konstanta), dan semua interface:
```csharp
interface IAdapterService      { Task<Result<IReadOnlyList<AdapterInfo>>> GetAdaptersAsync(bool physicalOnly = true); }
interface IIpConfigService     { Task<Result<bool>> SetStaticAsync(string alias, string ip, int prefix, string? gw);
                                 Task<Result<bool>> SetDhcpAsync(string alias);
                                 Task<Result<bool>> SetDnsAsync(string alias, string? dns1, string? dns2); }
interface IVlanService         { Task<Result<VlanCapability>> GetCapabilityAsync(string alias);   // supported? keyword? current value
                                 Task<Result<bool>> SetVlanAsync(string alias, int vlanId, CancellationToken ct); }
interface ITemplateValidator   { IReadOnlyList<ValidationError> Validate(NetworkTemplate t, IEnumerable<NetworkTemplate>? others); }
interface IAppLogger           { void Write(LogLevel level, string tag, string message); }   // + Info/Warn/Error/Debug
interface ITemplateRepository  { Task<Result<IReadOnlyList<NetworkTemplate>>> LoadAsync();
                                 Task<Result<bool>> SaveAsync(IEnumerable<NetworkTemplate> t); }
interface ISnapshotService     { Task<Result<string>> SaveAsync(AdapterInfo current);   // return path
                                 Task<Result<AdapterInfo>> LoadLatestAsync(string alias); }
interface IPingService         { Task<PingResult> PingOnceAsync(string host, int timeoutMs = 1000);
                                 IAsyncEnumerable<PingResult> PingContinuousAsync(string host, int intervalMs, CancellationToken ct); }
interface IHealthCheck         { string ModuleName { get; } Task<HealthResult> CheckAsync(); }
```
Semua method mengembalikan `Result` — **tidak melempar exception ke UI**.
Versi lengkap (dengan `CancellationToken ct = default` di semua method async) ada di `src/NetSwitch.Core/Interfaces/IServices.cs`.

### M-LOG — NetSwitch.Common
- Logger sederhana ke `<DataDir>\logs\yyyy-MM-dd.log`.
- `AppPaths.DataDir`: `data\` di sebelah .exe jika bisa ditulis, selain itu `%APPDATA%\NetSwitch\`. Semua modul ambil path dari sini.
- `settings.json` lokal per mesin (mis. adapter terakhir dipakai) — **tidak** disimpan di template.
- Format: `2026-12-09 10:15:02.123 [INFO ] [VLAN] Set VlanID 69 on 'Ethernet' OK (3.2s)`
- Setiap modul memakai tag tetap: `CORE, VAL, PS, ADP, NET, VLAN, TPL, SNAP, PING, APPLY, DIAG, UI`.
- Helper `IpHelper`: `MaskToPrefix`, `PrefixToMask`, `IsSameSubnet`, `IsValidIPv4`.
- Hapus log > 30 hari.

### M-VAL — NetSwitch.Validation
- IP valid & bukan network/broadcast; prefix 1–32; gateway satu subnet & ≠ IP; DNS valid; DNS2 tanpa DNS1 ditolak; VLAN 0–4094; nama unik; ping target valid IP/hostname.
- Mengembalikan daftar `AppError` dengan kode `VAL-xxx` (bisa beberapa sekaligus untuk ditampilkan di form).
- Full unit test.

### M-PS — NetSwitch.Shell
- `PowerShellRunner.RunAsync(script, timeout, ct)` → stdout, stderr, exit code, durasi. Dikirim via `-EncodedCommand`; interface `IPowerShellRunner` ada di modul Shell.
- Nilai dari user **selalu di-escape** (single-quote PowerShell: `'` → `''`) atau dikirim lewat parameter — tidak pernah concat mentah.
- Mode baca JSON (`| ConvertTo-Json -Depth 4`).
- Log setiap perintah yang dijalankan (tag `PS`) + durasi → saat error, perintah persisnya bisa dicopy dan dijalankan manual di PowerShell untuk troubleshoot.

### M-ADP — NetSwitch.Adapters
- `Get-NetAdapter`, `Get-NetIPConfiguration`, `Get-NetIPInterface`, `Get-NetAdapterAdvancedProperty -RegistryKeyword VlanID`.
- Filter adapter fisik (toggle "tampilkan semua").
- **Auto-pilih adapter** (plug & play): adapter terakhir dari `settings.json` jika ada; selain itu Ethernet fisik (802.3) yang `Up`; selain itu Ethernet fisik pertama.

### M-NET — NetSwitch.IpConfig
Static:
1. `Set-NetIPInterface -InterfaceAlias X -Dhcp Disabled`
2. `Remove-NetIPAddress -InterfaceAlias X -AddressFamily IPv4 -Confirm:$false`
3. `Remove-NetRoute -InterfaceAlias X -DestinationPrefix 0.0.0.0/0 -Confirm:$false` (abaikan jika tidak ada)
4. `New-NetIPAddress -InterfaceAlias X -IPAddress … -PrefixLength … [-DefaultGateway …]`
DNS: `Set-DnsClientServerAddress -ServerAddresses …` / `-ResetServerAddresses`.
DHCP: `Set-NetIPInterface -Dhcp Enabled` + hapus default route static + reset DNS.
Fallback: implementasi `NetshIpConfigService` (perintah `netsh` seperti di .bat).

### M-VLAN — NetSwitch.Vlan ⚠️ paling rawan
- VLAN tergantung **driver NIC** (Realtek/Intel tertentu), diakses sebagai Advanced Property.
- **Keyword VLAN berbeda per driver** (terbukti: Realtek PCIe GbE driver 1168.x dan Realtek Gaming 2.5GbE driver 10.79 memakai `RegVlanid`, bukan `VlanID`). Maka **deteksi per adapter** (capability probe):
  1. Cek keyword yang dikenal: `VlanID`, `RegVlanid` (daftar ditambah dari laporan `tools/nic-check`).
  2. Jika tidak ada: cari property (`-AllProperties`) yang keyword/DisplayName mengandung "vlan" + "id" dan bertipe angka dengan range sampai ≥ 4094. Abaikan `*PriorityVlanTag` (bukan ID).
  3. Simpan keyword yang ditemukan; set pakai `Set-NetAdapterAdvancedProperty -Name X -RegistryKeyword <keyword> -RegistryValue N`, lalu baca ulang untuk verifikasi.
- UI menampilkan badge `VLAN ✓ (<keyword>)` / `VLAN ✗` per adapter.
- Di luar scope v1: driver yang VLAN-nya lewat Intel PROSet/ANS (adapter virtual per VLAN) → backlog.
- Tidak didukung → error `VLAN-001`, UI menonaktifkan apply template ber-VLAN di adapter itu.
- Skip jika nilai sudah sama (hindari restart adapter percuma).
- Setelah set: adapter restart → polling sampai `Status = Up` **dan** interface IPv4 ada (timeout 15 s → `VLAN-003`).
- Fallback kedua: `Set-NetAdapter -VlanID` (hanya adapter tertentu).

### M-TPL — NetSwitch.Templates
- Load/save `templates.json`; tulis atomic (`.tmp` → replace) + `templates.bak.json`.
- Buat template contoh saat pertama jalan.
- `schemaVersion` + migrasi.
- Import/Export (file JSON) — opsional di v1, siapkan method-nya.

### M-SNAP — NetSwitch.Snapshot
- Sebelum apply: simpan `AdapterInfo` ke `<DataDir>\snapshots\<alias>_<timestamp>.json`.
- Rollback = buat template sementara dari snapshot lalu apply lewat Orchestrator, tanpa snapshot baru (aman diulang).
- Simpan 20 snapshot terakhir per adapter.

### M-PING — NetSwitch.Ping
- `PingOnceAsync`, `PingContinuousAsync` (pakai `IAsyncEnumerable` + `CancellationToken` → tombol Stop).
- Multi-host: ping beberapa target paralel (gateway + perangkat).
- `PingResult`: Host, Status (Success/TimedOut/Unreachable/Error), RTT ms, TTL, waktu.
- Statistik ala `ping.exe`: sent/received/loss %, min/avg/max.
- Ping tidak butuh admin & tidak mengubah apa pun → aman dipakai kapan saja.
- UI ping **tidak boleh membekukan form**: semua async, update UI via `IProgress<T>` / `BeginInvoke`.
- Ukuran buffer & TTL opsional (default 32 byte, TTL 128).

### M-APPLY — NetSwitch.Orchestration
`ApplyAsync(template, adapterAlias, IProgress<ApplyStep>, ct)`:
1. Validasi (M-VAL); cek dukungan VLAN jika `VlanId != 0`.
2. Snapshot (M-SNAP).
3. Set VLAN jika berubah → tunggu Up (M-VLAN).
4. Set IP static/DHCP (M-NET).
5. Set DNS (M-NET).
6. Verifikasi: baca ulang (M-ADP) & bandingkan target.
7. Ping target / gateway jika `PingAfterApply` (M-PING) — hasil ping **tidak** dianggap gagal apply, hanya info.
8. Gagal di langkah 3–6 → tawarkan Rollback.
- Setiap langkah dilaporkan: `[3/7] VLAN 1069… OK (3.1s)` — dan dicatat di log tag `APPLY`.
- Hanya satu apply berjalan pada satu waktu.
- Diuji dengan **fake service** (tanpa menyentuh jaringan asli).

### M-DIAG — NetSwitch.Diagnostics
Menu **Bantuan → Diagnostik** menjalankan semua `IHealthCheck`:
| Modul | Yang dicek |
|---|---|
| CORE/App | Berjalan sebagai Administrator? Versi app, versi Windows |
| PS | `powershell.exe` bisa dijalankan? Modul NetTCPIP & NetAdapter tersedia? |
| ADP | Ada adapter fisik terdeteksi? |
| VLAN | Adapter mana saja yang mendukung `VlanID` |
| TPL | `templates.json` bisa dibaca & valid? jumlah template |
| SNAP | Folder snapshot bisa ditulis? |
| PING | Ping `127.0.0.1` sukses? |
| LOG | Folder log bisa ditulis? |
Hasil ✅/⚠️/❌ per modul + tombol **"Copy laporan"** (teks berisi hasil cek + 50 baris log terakhir) untuk ditempel ke Claude Code saat troubleshoot.

### M-UI — NetSwitch.App (WinForms)
**MainForm**
```
┌──────────────────────────────────────────────────────────────────┐
│ Menu: File | Template | Tools (Ping) | Bantuan (Diagnostik, Log) │
│ Adapter: [Ethernet (Realtek PCIe GbE) ▼] [⟳]  Status: ● Up       │
│ Saat ini: 192.168.69.10/24  GW 192.168.69.1  DNS 8.8.8.8, 1.1.1.1│
│           VLAN 69 · Static                                        │
├──────────────────────────────┬───────────────────────────────────┤
│ Cari [______]  Grup [Semua▼] │ Detail template terpilih          │
│ ListView template            │ IP/Mask/GW/DNS/VLAN/Ping target   │
│  ● Kantor - LAN              │                                   │
│  ● VLAN 1069                 │ [Edit] [Duplikat] [Hapus] [+Baru] │
│  ● Ruijie default            │                                   │
├──────────────────────────────┴───────────────────────────────────┤
│ [ APPLY ]  [ Kembali ke DHCP ]  [ Rollback ]  [ Ping ]            │
│ Log panel (TextBox multiline, read-only, auto-scroll)             │
│ StatusStrip: Admin ✓ | Apply terakhir: VLAN 1069 10:15            │
└──────────────────────────────────────────────────────────────────┘
```
**TemplateEditorForm** — input + validasi live (ErrorProvider merah di field salah).
**PingForm** — input host (atau pilih dari template/gateway), tombol Start/Stop, tabel hasil, statistik loss/avg.
**DiagnosticsForm** — hasil health check + Copy laporan.

Aturan UI:
- Event handler di Form hanya memanggil Controller (1–3 baris). Logika di Controller/service.
- Semua operasi jaringan `async`; tombol dinonaktifkan selama proses; form tidak boleh freeze.
- Error ditampilkan dengan kode: *"[VLAN-001] Driver adapter 'Wi-Fi' tidak mendukung VLAN."*
- Tanpa `*.Designer.cs`: layout ditulis di kode, dipisah ke file partial `XxxForm.Layout.cs` (hanya membuat & menata kontrol) agar `XxxForm.cs` tetap tipis. Pakai `TableLayoutPanel`/`FlowLayoutPanel` + `AutoScaleMode.Dpi`, hindari posisi pixel absolut.

---

## 7. Error Code per Modul

| Prefix | Modul | Contoh |
|---|---|---|
| `APP-` | App/UI | `APP-001` tidak berjalan sebagai admin |
| `VAL-` | Validation | `VAL-003` gateway beda subnet |
| `PS-`  | Shell | `PS-001` powershell.exe gagal start, `PS-002` timeout, `PS-003` cmdlet error |
| `ADP-` | Adapters | `ADP-001` adapter tidak ditemukan |
| `NET-` | IpConfig | `NET-001` gagal set IP, `NET-002` gagal set DNS, `NET-003` input tidak valid, `NET-004` adapter sedang restart/nonaktif |
| `VLAN-`| Vlan | `VLAN-001` tidak didukung, `VLAN-002` gagal set, `VLAN-003` adapter tidak Up setelah timeout, `VLAN-004` di luar batas driver, `VLAN-005` gagal baca |
| `TPL-` | Templates | `TPL-001` file rusak, `TPL-002` gagal simpan, `TPL-003` versi lebih baru, `TPL-004` gagal dibuka |
| `SNAP-`| Snapshot | `SNAP-001` snapshot tidak ada, `SNAP-002` gagal simpan |
| `PING-`| Ping | `PING-001` host tidak valid |
| `APPLY-`| Orchestration | `APPLY-001` verifikasi tidak cocok, `APPLY-002` apply lain masih berjalan |

Daftar lengkap disimpan sebagai konstanta di `NetSwitch.Core/Errors/ErrorCodes.cs` dan didokumentasikan di README modul masing-masing.

---

## 8. Milestone

| # | Milestone | Modul | Selesai jika |
|---|---|---|---|
| M0 | Scaffold | Semua project kosong, referensi sesuai peta dependensi, manifest admin, MainForm kosong | App terbuka dengan UAC, `dotnet build` sukses |
| M1 | Core + Common + Validation | M-CORE, M-LOG, M-VAL | `dotnet test` hijau, log tertulis |
| M2 | Shell + Adapters | M-PS, M-ADP | MainForm menampilkan adapter + config saat ini |
| M3 | Ping | M-PING + PingForm | Ping sekali & kontinu jalan, form tidak freeze, Stop berfungsi |
| M4 | IpConfig | M-NET | Bisa set static/DHCP/DNS dari tombol uji |
| M5 | VLAN | M-VLAN | VLAN berubah di NIC kantor, adapter ditunggu sampai Up |
| M6 | Templates | M-TPL + TemplateEditorForm | CRUD template tersimpan permanen |
| M7 | Snapshot + Orchestration | M-SNAP, M-APPLY | Apply template sekali klik + ping otomatis + rollback |
| M8 | Diagnostics | M-DIAG + DiagnosticsForm | Laporan diagnostik bisa dicopy |
| M9 | Polish + Packaging | Icon, versi, publish single-file | `NetSwitch.exe` jalan di PC lain tanpa install .NET |

Ping sengaja di M3: tidak butuh admin & tidak mengubah jaringan → modul aman untuk belajar C# async sebelum masuk ke bagian berisiko.

**Satu milestone = satu sesi Claude Code = satu commit git.**

---

## 9. Alur Troubleshoot (kalau ada masalah)
1. Lihat kode error di UI → prefix menunjukkan modul.
2. Buka **Bantuan → Diagnostik** → modul mana yang ❌.
3. Buka log hari ini, filter tag modul tersebut (mis. `[VLAN]`).
4. Untuk modul PS/NET/VLAN/ADP: copy perintah PowerShell dari log → jalankan manual di PowerShell (Run as Admin) untuk memastikan masalahnya di Windows/driver atau di aplikasi.
5. Tempel laporan diagnostik + log ke Claude Code, sebutkan modulnya.

---

## 10. Checklist Uji Manual (PC kantor)
- [ ] Static tanpa gateway (Ruijie 10.44.77.x) + ping 10.44.77.200 otomatis.
- [ ] Static + gateway + 2 DNS.
- [ ] VLAN 0 → 69 → 1069 → 0 berturut-turut.
- [ ] Kembali ke DHCP (gateway lama hilang, DNS auto).
- [ ] Nama adapter berspasi ("Ethernet 2").
- [ ] Adapter tanpa dukungan VLAN → `VLAN-001`, tidak crash.
- [ ] Kabel dicabut saat apply → `VLAN-003`/timeout jelas, rollback bisa.
- [ ] Ping kontinu 10 menit → RAM stabil, UI tetap responsif.
- [ ] App dibuka tanpa admin → `APP-001` jelas.

---

## 11. Referensi: script .bat lama
- **Set_IP_untuk_Device_Ruijie_10.44.77.200.bat** — IP 10.44.77.201/24, tanpa gateway, VLAN 0, restart adapter.
- **SET_ke_VLAN_69.bat** — VLAN 69 → restart → IP 192.168.69.10/24 GW .1 → DNS 8.8.8.8 & 1.1.1.1.

Catatan:
1. Urutan VLAN → restart → IP sudah benar; dipertahankan di M-APPLY (+ tunggu adapter Up).
2. `DisplayName 'VLAN ID'` diganti `RegistryKeyword "VlanID"`.
3. `echo ... & VLAN ID 0` di batch: `&` dianggap pemisah perintah → tulis `^&` jika .bat masih dipakai.
4. Nama adapter hardcode `'Ethernet'` → di app dipilih dari dropdown.

---

## 12. Backlog (setelah v1)
- Tray icon + menu template (apply tanpa buka jendela).
- Global hotkey per template.
- Mode CLI: `NetSwitch.exe --apply "VLAN 1069"`.
- Tombol "Buka web UI" perangkat (mis. `http://10.44.77.200`).
- Multi-IP per adapter; IPv6.
- Ping: grafik latency, export CSV, traceroute, scan IP satu subnet (cari perangkat).
- Import/Export template untuk dibagi ke rekan kerja.
- Riwayat apply & template favorit.
