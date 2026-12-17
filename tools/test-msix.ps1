# Installs the packaged (Store) build from its build folder so you can try it before
# submitting. Needs Windows Developer Mode (Settings > System > For developers).
#
#   .\tools\test-msix.ps1              # build x64 Store layout, install it, launch it
#   .\tools\test-msix.ps1 -Remove      # uninstall it (also deletes its private data)
param([switch]$Remove, [switch]$NoLaunch)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
[xml]$manifest = Get-Content (Join-Path $root 'Teleprompter\Package.appxmanifest')
$name = $manifest.Package.Identity.Name

$installed = Get-AppxPackage -Name $name
if ($Remove) {
    if ($installed) { $installed | Remove-AppxPackage; Write-Host "Removed $name." } else { Write-Host "$name isn't installed." }
    return
}

Get-Process Teleprompter -ErrorAction SilentlyContinue | Stop-Process
if ($installed) { $installed | Remove-AppxPackage }

dotnet build (Join-Path $root 'Teleprompter\Teleprompter.csproj') -c Release -p:Platform=x64 -r win-x64 -p:StoreBuild=true -p:GenerateAppxPackageOnBuild=false
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

$layout = Get-ChildItem (Join-Path $root 'Teleprompter\bin\x64\Release') -Recurse -Filter AppxManifest.xml |
    Where-Object { $_.DirectoryName -match '\\win-x64$' } | Select-Object -First 1
if (-not $layout) { throw 'Packaged layout (win-x64\AppxManifest.xml) not found.' }

# The Store installs the Windows App SDK runtime automatically; locally we install it once.
if (-not (Get-AppxPackage -Name 'Microsoft.WindowsAppRuntime.2*' | Where-Object Architecture -eq 'X64')) {
    $dep = Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.windowsappsdk.runtime" -Recurse -Filter 'Microsoft.WindowsAppRuntime.2.msix' |
        Where-Object { $_.DirectoryName -match '\\win10-x64$' } | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $dep) { throw 'Windows App SDK runtime package not found in the NuGet cache.' }
    Write-Host "Installing Windows App SDK runtime from $($dep.FullName)"
    Add-AppxPackage -Path $dep.FullName
}

Add-AppxPackage -Register $layout.FullName
$pkg = Get-AppxPackage -Name $name
Write-Host "Installed $($pkg.PackageFullName)" -ForegroundColor Green

if (-not $NoLaunch) { Start-Process "shell:AppsFolder\$($pkg.PackageFamilyName)!App" }
