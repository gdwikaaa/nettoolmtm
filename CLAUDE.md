# CLAUDE.md — NetSwitch

Tool desktop Windows (**C# .NET 8, WinForms**) untuk apply template jaringan (IP, mask, gateway, DNS 1/2, VLAN ID) sekali klik, plus ping tool.
**Baca `PLAN.md` dulu** — arsitektur, modul, error code, dan milestone (M0–M9) ada di sana.

## Tentang developer
- Baru belajar C# (pernah Python basic). Saat membuat/mengubah file, **jelaskan singkat apa fungsinya dan konsep C# baru yang dipakai** (async/await, interface, record, dll).
- Bahasa komunikasi: Bahasa Indonesia. Kode, nama class, komentar kode: Bahasa Inggris. Teks UI: Bahasa Indonesia.

## Cara kerja
- Kerjakan **satu milestone per sesi** sesuai PLAN.md bagian 8. Cek "Progress" di bawah, kerjakan milestone berikutnya, lalu centang setelah selesai.
- Akhiri setiap milestone dengan: `dotnet build` sukses, `dotnet test` hijau, update README modul yang disentuh, dan commit git.
- Jangan kerjakan backlog sebelum v1 selesai, kecuali diminta.

## Aturan modular (wajib)
- Satu modul = satu project di `src/`. Ikuti peta dependensi di PLAN.md bagian 4; jangan tambah referensi antar modul selain ke `Core`/`Common`/`Shell` sesuai peta.
- Hanya `NetSwitch.App/Program.cs` yang menyambungkan implementasi ke interface.
- Method service mengembalikan `Result<T>` dengan `AppError` ber-kode (`VLAN-001`, dll) — jangan lempar exception ke UI. Kode baru wajib didaftarkan di `Core/Errors/ErrorCodes.cs` dan README modulnya.
- Setiap modul: tag log sendiri, `IHealthCheck` sendiri, `README.md` sendiri.
- Form WinForms tipis: event handler hanya memanggil Controller. Semua operasi jaringan/ping `async`, UI tidak boleh freeze.
- IDE: VS Code (tanpa designer). Layout form ditulis di `XxxForm.Layout.cs` (partial class) pakai `TableLayoutPanel`/`FlowLayoutPanel` + `AutoScaleMode.Dpi`; tanpa `*.Designer.cs`, tanpa posisi pixel absolut.

## Aturan teknis jaringan
- Nilai dari user tidak boleh di-concat mentah ke PowerShell; escape (`'` → `''`) atau pakai parameter.
- Log setiap perintah PowerShell yang dijalankan (supaya bisa dicoba manual saat troubleshoot).
- VLAN: keyword dideteksi per adapter (`VlanID`, `RegVlanid`, … — lihat PLAN M-VLAN), jangan hardcode; set **sebelum** IP, lalu tunggu adapter `Up` (timeout 15 s).
- Selalu snapshot sebelum apply.
- Ping pakai `System.Net.NetworkInformation.Ping`, bukan `ping.exe`.

- Template tidak menyimpan nama adapter (beda tiap mesin); adapter terpilih disimpan di `settings.json` lokal.
- Data portable: semua path lewat `AppPaths.DataDir` (`data\` di sebelah .exe, fallback `%APPDATA%\NetSwitch\`).

## Perintah
```
dotnet build
dotnet test
dotnet run --project src/NetSwitch.App
dotnet publish src/NetSwitch.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```
Butuh Administrator. Perubahan jaringan hanya bisa diuji di Windows asli; di luar Windows cukup build + unit test (pakai fake service).

## Progress
- [x] M0 Scaffold
- [x] M1 Core + Common + Validation
- [x] M2 Shell + Adapters
- [x] M3 Ping
- [x] M4 IpConfig
- [x] M5 VLAN
- [x] M6 Templates
- [x] M7 Snapshot + Orchestration
- [x] M8 Diagnostics
- [x] M9 Polish + Packaging
