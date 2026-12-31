# Builds the mod in Release and packs one ZIP into dist/Mods.
#   pwsh tools/build_mods.ps1                 build and pack
#   pwsh tools/build_mods.ps1 -InstallLocal   also copy to %APPDATA%\VintagestoryData\Mods
# The work is done by build_mods.py, so Windows and Linux produce the same archive.
# ASCII only: Windows PowerShell 5.1 misreads UTF-8 scripts without a BOM.
param([switch]$InstallLocal)

$ErrorActionPreference = 'Stop'
$arguments = @((Join-Path $PSScriptRoot 'build_mods.py'))
if ($InstallLocal) { $arguments += '--install-local' }

python @arguments
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
