# Builds the offline NuGet feed: restores every project of the solution from the public NuGet source into an isolated
# package cache and copies each package that was used into offline/packages. Run it once on a machine with network
# access; the feed then travels with the source archive (offline/ is not in git).
#
# Usage: pwsh scripts/pack-offline.ps1 [-Source <url>]
param([string]$Source = 'https://api.nuget.org/v3/index.json')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$cache = Join-Path ([System.IO.Path]::GetTempPath()) ("mw-nuget-" + [System.Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $cache | Out-Null
$env:NUGET_PACKAGES = $cache
try {
    if (Test-Path offline/packages) { Remove-Item -Recurse -Force offline/packages }
    New-Item -ItemType Directory -Path offline/packages | Out-Null

    # --source on the command line replaces the sources of NuGet.config (the repository config lists only the offline feed).
    dotnet restore MedievalWarfare.sln --source $Source --verbosity minimal
    if ($LASTEXITCODE -ne 0) { throw 'restore failed' }
    # Packages that the next milestones need (tools/offline is not part of the solution).
    dotnet restore tools/offline/OfflineExtras.csproj --source $Source --verbosity minimal
    if ($LASTEXITCODE -ne 0) { throw 'restore of tools/offline failed' }

    $packages = Get-ChildItem -Path $cache -Recurse -Filter *.nupkg
    foreach ($package in $packages) { Copy-Item $package.FullName offline/packages/ }
    Write-Host "offline/packages: $($packages.Count) packages"
}
finally {
    Remove-Item -Recurse -Force $cache -ErrorAction SilentlyContinue
}
