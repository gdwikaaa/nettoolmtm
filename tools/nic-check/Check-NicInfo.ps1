<#
.SYNOPSIS
    NetSwitch - read-only NIC & environment check.
    Collects OS, PowerShell, adapter, driver and VLAN support info.
    This script DOES NOT change any setting.
.USAGE
    Right-click Check-NicInfo.bat -> Run as administrator.
    Report is saved next to this script: NIC-Report_<COMPUTER>_<date>.txt
#>

$ErrorActionPreference = 'Continue'
$lines = New-Object System.Collections.Generic.List[string]

function Write-ReportLine {
    param([string]$Text = '')
    $lines.Add($Text)
    Write-Host $Text
}

function Format-YesNo {
    param([bool]$Value, [string]$NoText = 'TIDAK')
    if ($Value) { 'YA' } else { $NoText }
}

# ---------- Environment ----------
$os = Get-CimInstance Win32_OperatingSystem
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$isAdmin = ([Security.Principal.WindowsPrincipal]$identity).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)
$displayVersion = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' -ErrorAction SilentlyContinue).DisplayVersion

Write-ReportLine '================ NetSwitch - Cek NIC & Lingkungan ================'
Write-ReportLine ('Waktu        : {0}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
Write-ReportLine ('Komputer     : {0}' -f $env:COMPUTERNAME)
Write-ReportLine ('OS           : {0} {1} (build {2})' -f $os.Caption, $displayVersion, $os.BuildNumber)
Write-ReportLine ('Bahasa OS    : {0}' -f (Get-Culture).Name)
Write-ReportLine ('.NET 8 bisa  : {0}' -f (Format-YesNo ([int]$os.BuildNumber -ge 14393) 'TIDAK (butuh Win10 1607+)'))
Write-ReportLine ('Admin        : {0}' -f (Format-YesNo $isAdmin 'TIDAK - jalankan sebagai Administrator agar hasil lengkap'))
Write-ReportLine ('PowerShell   : {0}  LanguageMode={1}' -f $PSVersionTable.PSVersion, $ExecutionContext.SessionState.LanguageMode)
foreach ($moduleName in 'NetTCPIP', 'NetAdapter', 'DnsClient') {
    $found = [bool](Get-Module -ListAvailable -Name $moduleName)
    Write-ReportLine ('Modul {0,-10}: {1}' -f $moduleName, (Format-YesNo $found))
}

# ---------- Adapters ----------
$adapters = @(Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Sort-Object Name)
Write-ReportLine ''
Write-ReportLine ('Adapter fisik terdeteksi: {0}' -f $adapters.Count)

foreach ($a in $adapters) {
    Write-ReportLine ''
    Write-ReportLine ('---------------- Adapter: "{0}" ----------------' -f $a.Name)
    Write-ReportLine ('Deskripsi    : {0}' -f $a.InterfaceDescription)
    Write-ReportLine ('Status       : {0}  Speed={1}  Media={2}' -f $a.Status, $a.LinkSpeed, $a.PhysicalMediaType)
    Write-ReportLine ('MAC          : {0}  ifIndex={1}' -f $a.MacAddress, $a.ifIndex)
    Write-ReportLine ('Driver       : {0} v{1} ({2})' -f $a.DriverProvider, $a.DriverVersionString, $a.DriverDate)
    Write-ReportLine ('PnP ID       : {0}' -f $a.PnPDeviceID)

    # VLAN via RegistryKeyword "VlanID" (method planned for NetSwitch)
    $vlan = Get-NetAdapterAdvancedProperty -Name $a.Name -RegistryKeyword 'VlanID' -ErrorAction SilentlyContinue
    if ($vlan) {
        Write-ReportLine ('VLAN (VlanID): DIDUKUNG  nilai sekarang={0}  DisplayName="{1}"  range={2}-{3}' -f `
            ($vlan.RegistryValue -join ','), $vlan.DisplayName, $vlan.NumericParameterMinValue, $vlan.NumericParameterMaxValue)
    } else {
        Write-ReportLine 'VLAN (VlanID): TIDAK DIDUKUNG lewat RegistryKeyword VlanID'
    }

    # Other VLAN-related properties (e.g. Intel "*PriorityVLANTag")
    $vlanProps = @(Get-NetAdapterAdvancedProperty -Name $a.Name -AllProperties -ErrorAction SilentlyContinue |
        Where-Object { $_.RegistryKeyword -match 'vlan' -or $_.DisplayName -match 'vlan' })
    foreach ($p in $vlanProps) {
        Write-ReportLine ('  prop VLAN  : Keyword="{0}" DisplayName="{1}" Value={2}' -f `
            $p.RegistryKeyword, $p.DisplayName, ($p.RegistryValue -join ','))
    }

    # Current IPv4 config
    $ipIf = Get-NetIPInterface -InterfaceIndex $a.ifIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue
    $ips = @(Get-NetIPAddress -InterfaceIndex $a.ifIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        ForEach-Object { '{0}/{1}' -f $_.IPAddress, $_.PrefixLength })
    $gws = @(Get-NetRoute -InterfaceIndex $a.ifIndex -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue |
        ForEach-Object { $_.NextHop })
    $dns = (Get-DnsClientServerAddress -InterfaceIndex $a.ifIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue).ServerAddresses

    Write-ReportLine ('IPv4         : {0}  DHCP={1}' -f ($ips -join ', '), $ipIf.Dhcp)
    Write-ReportLine ('Gateway      : {0}' -f ($gws -join ', '))
    Write-ReportLine ('DNS          : {0}' -f ($dns -join ', '))
}

# ---------- Save report ----------
$fileName = 'NIC-Report_{0}_{1}.txt' -f $env:COMPUTERNAME, (Get-Date -Format 'yyyyMMdd-HHmm')
$outPath = Join-Path $PSScriptRoot $fileName
try {
    $lines | Out-File -FilePath $outPath -Encoding utf8 -ErrorAction Stop
    Write-Host ''
    Write-Host ('Laporan disimpan: {0}' -f $outPath) -ForegroundColor Green
} catch {
    Write-Host ('Gagal menyimpan laporan: {0}' -f $_.Exception.Message) -ForegroundColor Red
}
