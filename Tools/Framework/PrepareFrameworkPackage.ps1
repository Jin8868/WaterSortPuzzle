[CmdletBinding()]
param([string]$FrameworkPath)

$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if (-not $FrameworkPath) {
    $config = Get-Content -LiteralPath (Join-Path $repoRoot 'bootstrap.json') -Raw | ConvertFrom-Json
    $FrameworkPath = Join-Path $repoRoot $config.framework.directory
}

$packageRoot = Join-Path $repoRoot 'LocalPackages'
$packagePath = Join-Path $packageRoot 'com.alloy.framework'
$stagingPath = Join-Path $packageRoot '.alloy-package-staging'
$archivePath = Join-Path $stagingPath 'framework.tar'
$incomingPath = Join-Path $stagingPath 'incoming'
$backupPath = Join-Path $stagingPath 'previous'
$exclusions = @(
    ':(exclude)Runtime/AudioWwise'
    ':(exclude)Runtime/AudioWwise.meta'
    ':(exclude)Editor/WwiseAudio'
    ':(exclude)Editor/WwiseAudio.meta'
    ':(exclude)Tools~/Wwise'
)
if (Test-Path -LiteralPath (Join-Path $repoRoot 'UnityProj/Assets/Scripts/Bootstrap/Wwise/Game.Wwise.asmdef')) {
    $exclusions = @()
}

New-Item -ItemType Directory -Path $packageRoot -Force | Out-Null
# The fixed staging directory also prevents overlapping package refreshes.
New-Item -ItemType Directory -Path $stagingPath | Out-Null
try {
    New-Item -ItemType Directory -Path $incomingPath | Out-Null
    & git -C $FrameworkPath archive --format=tar --output=$archivePath HEAD -- . @exclusions
    if ($LASTEXITCODE -ne 0) { throw "Could not archive Alloy Framework from '$FrameworkPath'." }

    & tar -xf $archivePath -C $incomingPath
    if ($LASTEXITCODE -ne 0) { throw 'Could not extract the local Alloy Framework package.' }
    if (-not (Test-Path -LiteralPath (Join-Path $incomingPath 'package.json') -PathType Leaf)) {
        throw 'The Alloy Framework archive does not contain a package.json.'
    }

    # Include the checked-out installer while developing both repositories before a framework release.
    foreach ($file in @('Editor/FrameworkModuleWindow.cs','Editor/FrameworkModuleWindow.cs.meta',
        'Tools~/Modules/ModuleTransaction.ps1')) {
        $target = Join-Path $incomingPath $file
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
        [IO.File]::Copy((Join-Path $FrameworkPath $file), $target, $true)
    }

    & git -C $repoRoot apply --directory=LocalPackages/.alloy-package-staging/incoming Tools/Framework/GMEntryFPS.patch
    if ($LASTEXITCODE -ne 0) { throw 'Could not apply the GM entry FPS customization.' }

    if (Test-Path -LiteralPath $packagePath -PathType Container) {
        [IO.Directory]::Move($packagePath, $backupPath)
    }
    try {
        [IO.Directory]::Move($incomingPath, $packagePath)
    }
    catch {
        if (Test-Path -LiteralPath $backupPath -PathType Container) {
            [IO.Directory]::Move($backupPath, $packagePath)
        }
        throw
    }
}
finally {
    # Preserve the old package for recovery if replacing and restoring it both failed.
    if ((Test-Path -LiteralPath $packagePath -PathType Container) -or
        -not (Test-Path -LiteralPath $backupPath -PathType Container)) {
        $resolvedStagingPath = (Resolve-Path -LiteralPath $stagingPath).ProviderPath
        if ($resolvedStagingPath -eq $stagingPath) {
            Remove-Item -LiteralPath $resolvedStagingPath -Recurse -Force
        }
    }
}

Write-Host "[ok] Local framework package: $packagePath"
