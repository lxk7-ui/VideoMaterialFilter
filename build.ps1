param(
    [string]$Out = (Join-Path $PSScriptRoot "bin\Bxe.exe")
)
# Builds Bxe.exe for .NET Framework 4.6+ (built into Windows 10/11) with the Roslyn compiler
# from the .NET SDK, the same way Axe is built. No NuGet packages or Visual Studio needed.
$ErrorActionPreference = "Stop"
$sdk = Get-ChildItem "C:\Program Files\dotnet\sdk" -Directory | Sort-Object { [version]($_.Name -replace '[^0-9.].*$', '') } -Descending | Select-Object -First 1
$csc = Join-Path $sdk.FullName "Roslyn\bincore\csc.dll"
$ref = "C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.1"
if (-not (Test-Path $csc)) { throw "Roslyn compiler not found: $csc" }
$names = @("mscorlib.dll", "System.dll", "System.Core.dll", "System.Xaml.dll", "System.Web.Extensions.dll",
           "WindowsBase.dll", "PresentationCore.dll", "PresentationFramework.dll")
if (Test-Path (Join-Path $ref "mscorlib.dll")) {
    $refs = $names | ForEach-Object { "/reference:" + (Join-Path $ref $_) }
} else {
    # Reference pack removed (it went missing on this PC in Nov 2026): compile against the .NET Framework 4.x that
    # ships with Windows instead. Same assembly identities (4.0.0.0), so the exe runs the same; WPF lives in WPF\.
    $fw = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
    $refs = $names | ForEach-Object {
        $p = Join-Path $fw $_
        if (-not (Test-Path $p)) { $p = Join-Path $fw "WPF\$_" }
        if (-not (Test-Path $p)) { throw ".NET Framework assemblies not found: $ref, $fw" }
        "/reference:" + $p
    }
    Write-Host "note: reference pack missing, building against $fw"
}
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
$ico = Join-Path $PSScriptRoot "Bxe.ico"
$src = Get-ChildItem (Join-Path $PSScriptRoot "src") -Filter *.cs | ForEach-Object { $_.FullName }
$cscArgs = @("exec", $csc, "/nologo", "/noconfig", "/nostdlib+", "/target:winexe", "/platform:anycpu", "/optimize+",
          "/langversion:latest", "/utf8output", "/codepage:65001", "/warn:4", "/out:$Out")
if (Test-Path $ico) { $cscArgs += "/win32icon:$ico" }
$cscArgs += $refs + $src
$log = & dotnet @cscArgs 2>&1
$log | Where-Object { $_ -match 'error|warning' } | ForEach-Object { Write-Host $_ }
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
Get-Item $Out | Select-Object FullName, Length, LastWriteTime
