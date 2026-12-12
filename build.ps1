# Builds Make my Web Compressor:
#   1. compiles src\*.cs into build\MakeMyWebCompressor.exe with the C# compiler built into Windows
#   2. copies FFmpeg next to it (build\ffmpeg\)
#   3. builds the installer with Inno Setup -> dist\MakeMyWebCompressor-Setup-<version>.exe
# The version number lives only in src\Program.cs (AssemblyVersion).
# Usage:  powershell -ExecutionPolicy Bypass -File build.ps1 [-NoInstaller]

param([switch]$NoInstaller)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$build = Join-Path $root 'build'
New-Item -ItemType Directory -Force $build, (Join-Path $build 'ffmpeg') | Out-Null

# --- 1. Compile ---------------------------------------------------------------
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$ico = Join-Path $root 'assets\app.ico'
$exe = Join-Path $build 'MakeMyWebCompressor.exe'
& $csc /nologo /target:winexe /optimize+ /platform:anycpu "/out:$exe" "/win32icon:$ico" "/lib:$fw\WPF" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xaml.dll `
    /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Web.Extensions.dll `
    (Join-Path $root 'src\*.cs')
if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
Write-Host "Compiled $exe"

# --- 2. FFmpeg --------------------------------------------------------------
$ff = (Get-Command ffmpeg.exe -ErrorAction SilentlyContinue).Source
if (-not $ff) { throw 'FFmpeg not found on PATH (winget install Gyan.FFmpeg)' }
$ffbin = Split-Path $ff
$dst = Join-Path $build 'ffmpeg\ffmpeg.exe'
if (-not (Test-Path $dst) -or (Get-Item $ff).LastWriteTime -ne (Get-Item $dst).LastWriteTime) { Copy-Item $ff $dst -Force }
$lic = Join-Path (Split-Path $ffbin) 'LICENSE'
if (Test-Path $lic) { Copy-Item $lic (Join-Path $build 'ffmpeg\LICENSE.txt') -Force }
Write-Host 'Copied FFmpeg'

# --- 3. Installer -----------------------------------------------------------
if ($NoInstaller) { return }
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup not found (winget install JRSoftware.InnoSetup)' }
$version = [regex]::Match((Get-Content (Join-Path $root 'src\Program.cs') -Raw), 'AssemblyVersion\("(\d+\.\d+\.\d+)').Groups[1].Value
& $iscc /Q "/DAppVersion=$version" (Join-Path $root 'installer.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer build failed' }
Get-ChildItem (Join-Path $root 'dist') -Filter *.exe | ForEach-Object { Write-Host ("Installer: {0} ({1:N0} MB)" -f $_.FullName, ($_.Length / 1MB)) }
