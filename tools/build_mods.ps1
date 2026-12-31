# Builds all mods in Release and packs them into dist/Mods.
#   pwsh tools/build_mods.ps1                 build and pack
#   pwsh tools/build_mods.ps1 -InstallLocal   also copy to %APPDATA%\VintagestoryData\Mods
# ASCII only: Windows PowerShell 5.1 misreads UTF-8 scripts without a BOM.
param([switch]$InstallLocal)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path (Join-Path $root 'dist') 'Mods'
$projects = 'WarhammerCore', 'FactionEmpire', 'FactionSylvania'

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item $dist -ItemType Directory -Force | Out-Null

$archives = foreach ($project in $projects) {
    $dir = Join-Path (Join-Path $root 'src') $project
    $output = Join-Path (Join-Path $dir 'bin') 'Pack'
    if (Test-Path $output) { Remove-Item $output -Recurse -Force }

    dotnet build (Join-Path $dir "$project.csproj") -c Release -o $output --nologo -v minimal | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $project" }

    $info = Get-Content (Join-Path $dir 'modinfo.json') -Raw | ConvertFrom-Json
    $target = Join-Path $dist "$($info.modid)_$($info.version).zip"

    # Only the mod itself goes into the archive: a build also copies the assets of referenced mods.
    # Forward slashes keep the archive readable on Linux servers.
    $files = @(Get-ChildItem $output -File | Where-Object { $_.Name -in "$project.dll", "$project.pdb", 'modinfo.json' })
    $files += @(Get-ChildItem (Join-Path (Join-Path $output 'assets') $info.modid) -File -Recurse)
    $zip = [System.IO.Compression.ZipFile]::Open($target, 'Create')
    try {
        foreach ($file in $files) {
            $entry = $file.FullName.Substring($output.Length + 1).Replace('\', '/')
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $entry)
        }
    }
    finally { $zip.Dispose() }
    $target
}

$archives | ForEach-Object { Write-Host "Packed $_" }

if ($InstallLocal) {
    if (-not $env:APPDATA) { throw '-InstallLocal needs %APPDATA%, so it only works on Windows.' }
    $mods = Join-Path (Join-Path $env:APPDATA 'VintagestoryData') 'Mods'
    New-Item $mods -ItemType Directory -Force | Out-Null
    foreach ($project in 'whcore', 'whempire', 'whsylvania') {
        Get-ChildItem $mods -Filter "${project}_*.zip" | Remove-Item -Force
    }
    $archives | ForEach-Object { Copy-Item $_ $mods -Force }
    Write-Host "Installed to $mods"
}
