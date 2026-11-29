param(
    [string]$Version = "v3.1",
    # Folder that receives Bxe\ (and the zip next to it).
    [string]$OutRoot = (Join-Path (Split-Path $PSScriptRoot) "视频素材工具_v2"),
    [switch]$NoZip
)
# Assembles the portable Bxe folder: exe + icon + docs + default rules + runtime\
# (runtime.ps1 builds runtime\ the first time), then zips it as Bxe_<version>_便携版.zip.
$ErrorActionPreference = "Stop"
& (Join-Path $PSScriptRoot "build.ps1") | Out-Null
$app = Join-Path $OutRoot "Bxe"
New-Item -ItemType Directory -Force $app | Out-Null
# Up to v2.4 the package folder was 素材筛选器\: its runtime (Python + libraries + small model) is the same,
# so it is copied over instead of being built again (which needs the network).
$old = Join-Path $OutRoot "素材筛选器"
if (-not (Test-Path (Join-Path $app "runtime\python\python.exe")) -and (Test-Path (Join-Path $old "runtime\python\python.exe"))) {
    Write-Host "copying runtime from $old"
    New-Item -ItemType Directory -Force (Join-Path $app "runtime") | Out-Null
    foreach ($d in "python", "models") {
        & robocopy (Join-Path $old "runtime\$d") (Join-Path $app "runtime\$d") /E /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "copying runtime\$d failed ($LASTEXITCODE)" }
    }
    $global:LASTEXITCODE = 0
}
if (-not (Test-Path (Join-Path $app "runtime\python\python.exe"))) {
    & (Join-Path $PSScriptRoot "runtime.ps1") -Pkg $app
} else {
    & (Join-Path $PSScriptRoot "runtime.ps1") -Pkg $app -KeepPython
}

Copy-Item (Join-Path $PSScriptRoot "bin\Bxe.exe") $app -Force
Copy-Item (Join-Path $PSScriptRoot "Bxe.ico") $app -Force
Copy-Item (Join-Path $PSScriptRoot "package\使用说明.txt") $app -Force
Copy-Item (Join-Path $PSScriptRoot "package\创建桌面快捷方式.vbs") $app -Force
Copy-Item (Join-Path $PSScriptRoot "package\设置.ini") $app -Force
# Anything a test run left behind (the package ships with an empty 筛选记忆 and only the small model),
# and the old names.
foreach ($f in "上次设置.json", "上次设置.json.tmp", "运行日志.txt", "_Render.exe", "筛选记忆.txt", "筛选记忆_清空前.txt", "AI密钥.dat", "AI密钥.dat.tmp", "素材筛选器.exe", "素材筛选器.ico") {
    $p = Join-Path $app $f
    if (Test-Path $p) { Remove-Item -LiteralPath $p -Force }
}
Get-ChildItem (Join-Path $app "runtime\models") -Directory | Where-Object { $_.Name -ne "faster-whisper-small" } |
    ForEach-Object { Write-Host "removing test model folder $($_.Name)"; Remove-Item -LiteralPath $_.FullName -Recurse -Force }
# runtime\app holds only the engine; a models folder there is a download left by running the engine by hand.
Get-ChildItem (Join-Path $app "runtime\app") -Force | Where-Object { $_.Name -notin "shaixuan.py", "__pycache__" } |
    ForEach-Object { Write-Host "removing leftover runtime\app\$($_.Name)"; Remove-Item -LiteralPath $_.FullName -Recurse -Force }
Get-ChildItem $app -File | Select-Object Name, Length | Format-Table -AutoSize | Out-String | Write-Host
if ($NoZip) { return }

$zip = Join-Path $OutRoot ("Bxe_{0}_便携版.zip" -f $Version)
if (Test-Path $zip) { Remove-Item -LiteralPath $zip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($app, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $true)
Get-Item $zip | Select-Object FullName, @{ n = "MB"; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-List | Out-String | Write-Host
