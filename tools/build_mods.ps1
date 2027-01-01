# Builds the mod in Release and packs one ZIP into dist/Mods.
#   pwsh tools/build_mods.ps1           build and pack
#   pwsh tools/build_mods.ps1 -Deploy   also copy into the game's Mods folder, if there is one
#   Folder order: VS_MODS_DIR, %APPDATA%\VintagestoryData\Mods, VintagestoryData\Mods next to VS_INSTALL_DIR.
# The work is done by build_mods.py, so Windows and Linux produce the same archive.
# ASCII only: Windows PowerShell 5.1 misreads UTF-8 scripts without a BOM.
param([switch]$Deploy, [switch]$InstallLocal)

$ErrorActionPreference = 'Stop'

# Vintage Story 1.22 runs on .NET 10, an older SDK cannot build the mod.
$sdks = @()
if (Get-Command dotnet -ErrorAction SilentlyContinue) { $sdks = @(dotnet --list-sdks) }
if (-not ($sdks -match '^10\.')) {
    # Ukrainian hint in UTF-8 Base64, because this file must stay ASCII:
    # ".NET 10 SDK is missing. Install it with: winget install Microsoft.DotNet.SDK.10, then open a new window."
    $hint = @(
        '0J/QvtGC0YDRltCx0LXQvSAuTkVUIDEwIFNESywg0LAg0LnQvtCz0L4g0L3QtSDQt9C90LDQudC00LXQvdC+LiDQktGB0YLQsNC9',
        '0L7QstGW0YLRjCDQudC+0LPQviDQutC+0LzQsNC90LTQvtGOOgoKICAgIHdpbmdldCBpbnN0YWxsIE1pY3Jvc29mdC5Eb3ROZXQu',
        'U0RLLjEwCgrQn9C+0YLRltC8INC30LDQutGA0LjQudGC0LUg0YbQtSDQstGW0LrQvdC+IFBvd2VyU2hlbGwsINCy0ZbQtNC60YDQ',
        'uNC50YLQtSDQvdC+0LLQtSDQuSDQt9Cw0L/Rg9GB0YLRltGC0Ywg0YHQutGA0LjQv9GCINGJ0LUg0YDQsNC3Lg=='
    ) -join ''
    [Console]::OutputEncoding = [Text.Encoding]::UTF8
    Write-Host ([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($hint))) -ForegroundColor Yellow
    exit 1
}
$arguments = @((Join-Path $PSScriptRoot 'build_mods.py'))
if ($Deploy -or $InstallLocal) { $arguments += '--deploy' }

python @arguments
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
