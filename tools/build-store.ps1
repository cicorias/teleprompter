# Builds Microsoft Store upload packages (.msixupload) for x64 and ARM64.
# They're unsigned: Partner Center signs them, so no certificate is needed.
#
#   .\tools\build-store.ps1                  # version from Package.appxmanifest
#   .\tools\build-store.ps1 -Version 1.0.1   # bump the version (commit the manifest change)
#   .\tools\build-store.ps1 -Wack            # then run the App Certification Kit (asks for elevation)
#
# Output: artifacts\AppPackages\Teleprompter_<version>_<arch>.msixupload
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [string[]]$Platforms = @('x64', 'ARM64'),
    [switch]$Wack,
    # CI builds before the app name is reserved; the packages are then for validation only.
    [switch]$AllowPlaceholderIdentity
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$proj = Join-Path $root 'Teleprompter\Teleprompter.csproj'
$manifestPath = Join-Path $root 'Teleprompter\Package.appxmanifest'
$out = Join-Path $root 'artifacts\AppPackages'

[xml]$manifest = Get-Content $manifestPath
$identity = $manifest.Package.Identity
if ($identity.Name -match 'PLACEHOLDER' -or $identity.Publisher -match 'PLACEHOLDER') {
    if (-not $AllowPlaceholderIdentity) {
        throw "Package.appxmanifest has a PLACEHOLDER identity. Copy it from Partner Center > Product identity (see docs\microsoft-store.md)."
    }
    Write-Warning "Placeholder identity ($($identity.Name)): these packages are for validation only and Partner Center will reject them."
}

if ($Version) {
    # The Store requires the 4th part to be 0.
    $identity.Version = "$Version.0"
    $manifest.Save($manifestPath)
    Write-Host "Manifest version set to $Version.0 - commit Package.appxmanifest." -ForegroundColor Cyan
}
$pkgVersion = $identity.Version
if ($pkgVersion -notmatch '^\d+\.\d+\.\d+\.0$') { throw "Manifest version $pkgVersion must look like x.y.z.0" }
$semver = $pkgVersion -replace '\.0$', ''

if (Test-Path $out) { Remove-Item -Recurse -Force $out }

foreach ($p in $Platforms) {
    $rid = if ($p -eq 'ARM64') { 'win-arm64' } else { 'win-x64' }
    Write-Host "`n=== $p ($pkgVersion) ===" -ForegroundColor Cyan
    dotnet build $proj -c Release -p:Platform=$p -r $rid -p:StoreBuild=true -p:Version=$semver
    if ($LASTEXITCODE -ne 0) { throw "Build failed for $p" }
}

$uploads = @(Get-ChildItem $out -Filter *.msixupload)
if ($uploads.Count -ne $Platforms.Count) { throw "Expected $($Platforms.Count) .msixupload files, found $($uploads.Count)" }
Write-Host "`nUpload these in Partner Center > Packages:" -ForegroundColor Green
$uploads | ForEach-Object { Write-Host ("  {0}  ({1:N0} MB)" -f $_.FullName, ($_.Length / 1MB)) }

if ($Wack) {
    $appcert = "${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\appcert.exe"
    if (-not (Test-Path $appcert)) { throw "appcert.exe not found: install the Windows SDK's App Certification Kit." }
    $msix = Get-ChildItem $out -Recurse -Filter "Teleprompter_${pkgVersion}_x64.msix" | Select-Object -First 1
    $reportDir = Join-Path $root 'artifacts\wack'
    New-Item -ItemType Directory -Force $reportDir | Out-Null
    $report = Join-Path $reportDir "wack-$pkgVersion-x64.xml"
    if (Test-Path $report) { Remove-Item $report }

    Write-Host "`nRunning the App Certification Kit on $($msix.Name). It installs, launches and removes the package; leave the machine alone." -ForegroundColor Cyan
    # appcert needs admin. Windows sudo (Settings > System > For developers) gives one UAC prompt.
    $sudo = Get-Command sudo.exe -ErrorAction SilentlyContinue
    if ($sudo) {
        & $sudo.Source $appcert reset | Out-Null
        & $sudo.Source $appcert test -appxpackagepath $msix.FullName -reportoutputpath $report
    } else {
        Start-Process $appcert -Verb RunAs -Wait -ArgumentList 'reset'
        Start-Process $appcert -Verb RunAs -Wait -ArgumentList @('test', '-appxpackagepath', "`"$($msix.FullName)`"", '-reportoutputpath', "`"$report`"")
    }
    if (-not (Test-Path $report)) { throw "No WACK report was written." }

    [xml]$r = Get-Content $report
    Write-Host "`nWACK overall result: $($r.REPORT.OVERALL_RESULT)" -ForegroundColor Yellow
    foreach ($t in $r.SelectNodes('//TEST')) {
        $res = $t.RESULT.'#cdata-section'
        if (-not $res) { $res = $t.RESULT }
        if ($res -ne 'PASS') {
            $opt = if ($t.OPTIONAL -eq 'TRUE') { ' (optional)' } else { '' }
            Write-Host "  [$res]$opt $($t.NAME)"
            foreach ($m in $t.SelectNodes('MESSAGES/MESSAGE')) { Write-Host "      $($m.TEXT)" }
        }
    }
    Write-Host "Report: $report"
}
