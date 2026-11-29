[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Wwise','HybridCLR','Luban')][string]$Module,
    [Parameter(Mandatory)][ValidateSet(0,1)][int]$Enabled
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$project = Join-Path $root 'UnityProj'
$package = Join-Path $root 'LocalPackages/com.alloy.framework'
$assets = Join-Path $project 'Assets'
$install = $Enabled -eq 1
$moduleConfig = Join-Path $project 'ProjectSettings/AlloyModules.json'
$manifest = Join-Path $project 'Packages/manifest.json'
$cache = Join-Path $root 'LocalBackups'
. (Join-Path $package 'Tools~/Modules/ModuleTransaction.ps1')

# Move directories together with their existing GUIDs, preserving changes across switches.
function Switch-ModulePath([string]$inactive, [string]$active, [bool]$required = $true) {
    $source = $inactive
    $target = $active
    if (!$install) { $source = $active; $target = $inactive }
    if (Test-Path -LiteralPath $source) { Move-ModulePath $source $target }
    elseif ($required -and !(Test-Path -LiteralPath $target)) { throw "Missing module input: $source" }
}

function Switch-AssetTree([string]$inactive, [string]$active, [bool]$required = $true) {
    Switch-ModulePath $inactive $active $required
    Switch-ModulePath ($inactive + '.meta') ($active + '.meta') $required
}

function Set-WwiseIntegration {
    . (Join-Path $PSScriptRoot 'WwiseCollectors.ps1')
    $sdkCache = Join-Path $cache 'WwiseRuntime'
    $bridge = 'Scripts/Bootstrap/Wwise'

    # Accept either the parked SDK or an already integrated Unity project with the target binaries.
    foreach ($relative in @('Wwise/API/Runtime/Plugins/Android/arm64-v8a/Release/libAkUnitySoundEngine.so',
        'Wwise/API/Runtime/Plugins/Windows/x86_64/Release/AkUnitySoundEngine.dll',
        'Wwise/ScriptableObjects/AkWwiseInitializationSettings.asset',
        'Res/WwiseAudio/Android/AlloyAudioManifest.json', 'Res/WwiseAudio/Windows/AlloyAudioManifest.json')) {
        if ($install -and !(Test-Path -LiteralPath (Join-Path $sdkCache $relative)) -and
            !(Test-Path -LiteralPath (Join-Path $assets $relative))) {
            throw "Wwise SDK / generated SoundBanks missing: $relative. Supply them in '$sdkCache' or '$assets'."
        }
    }
    foreach ($relative in @('Wwise','WwiseSettings.xml','Res/WwiseAudio')) {
        Switch-AssetTree (Join-Path $sdkCache $relative) (Join-Path $assets $relative)
    }
    Switch-AssetTree (Join-Path $PSScriptRoot "ModuleSources/Wwise/Assets/$bridge") (Join-Path $assets $bridge)

    $bootstrap = [IO.File]::ReadAllText((Join-Path $root 'bootstrap.json')) | ConvertFrom-Json
    $framework = Join-Path $root $bootstrap.framework.directory
    foreach ($relative in @('Runtime/AudioWwise','Runtime/AudioWwise.meta','Editor/WwiseAudio',
        'Editor/WwiseAudio.meta','Tools~/Wwise')) {
        $active = Join-Path $package $relative
        if ($install -and !(Test-Path -LiteralPath $active)) {
            $copy = New-ModuleStagePath
            Copy-Item -LiteralPath (Join-Path $framework $relative) -Destination $copy -Recurse -ErrorAction Stop
            Move-ModulePath $copy $active
        } elseif (!$install -and (Test-Path -LiteralPath $active)) {
            # Only the generated framework mirror is removed; reinstall uses the current framework checkout.
            Move-ModulePath $active (New-ModuleStagePath)
        }
    }
    $collector = Join-Path $assets 'Settings/YooAsset/AssetBundleCollectorSetting.asset'
    Set-ModuleText $collector (Update-WwiseCollectors ([IO.File]::ReadAllText($collector)) $install)
    Set-WwisePlayerSettings $install
}

function Set-HybridIntegration {
    Set-ModuleDependency $manifest 'com.code-philosophy.hybridclr' 'https://github.com/focus-creative-games/hybridclr_unity.git#v8.14.1' $install
    Set-ModuleAssemblyReferences (Join-Path $assets 'Scripts/Bootstrap/Game.Bootstrap.asmdef') @('Alloy.HybridCLR') $install
    Set-ModuleAssemblyReferences (Join-Path $assets 'Scripts/Bootstrap/Game.Bootstrap.asmdef') @('Game.Runtime') (!$install)
    Set-ModuleAssemblyReferences (Join-Path $assets 'Scripts/Editor/HotUpdate/Game.HotUpdate.Editor.asmdef') @('Alloy.HybridCLR','HybridCLR.Editor') $install
    $boot = Join-Path $assets 'Resources/GameHotUpdateSettings.asset'
    $yaml = [IO.File]::ReadAllText($boot)
    $field = [regex]'(?m)^  m_codeMode: [01](?=\r?$)'
    if ($field.Matches($yaml).Count -ne 1) { throw "Cannot locate code mode in $boot" }
    Set-ModuleText $boot ($field.Replace($yaml, "  m_codeMode: $Enabled"))

    # Preserve SDK version-specific local state while removing generated player inputs on uninstall.
    foreach ($relative in @('HybridCLRData','ProjectSettings/HybridCLRSettings.asset','Assets/HybridCLRGenerate',
        'Assets/HybridCLRGenerate.meta','Assets/Res/HotUpdateCode','Assets/Res/HotUpdateCode.meta',
        'Assets/Resources/AlloyHotUpdateIdentity.json','Assets/Resources/AlloyHotUpdateIdentity.json.meta')) {
        Switch-ModulePath (Join-Path $cache "HybridCLR/$relative") (Join-Path $project $relative) $false
    }
}

function Set-LubanIntegration {
    Set-ModuleDependency $manifest 'com.code-philosophy.luban' 'https://github.com/focus-creative-games/luban_unity.git#061314200e2f03307c4d90b448e1de7b85431905' $install
    Set-ModuleAssemblyReferences (Join-Path $assets 'Scripts/Runtime/Game.Runtime.asmdef') @('Luban.Runtime') $install
    Switch-AssetTree (Join-Path $PSScriptRoot 'ModuleSources/Luban/Data') (Join-Path $assets 'Res/Config/Luban')
}

Invoke-ModuleTransaction $root (Join-Path $project 'Library/AlloyModuleInstaller') {
    $configuration = [IO.File]::ReadAllText($moduleConfig) | ConvertFrom-Json
    $entries = @($configuration.Modules | Where-Object { $_.ID -eq $Module })
    if ($entries.Count -ne 1) { throw "Invalid project module configuration: $Module" }
    switch ($Module) {
        'Wwise' { Set-WwiseIntegration }
        'HybridCLR' { Set-HybridIntegration }
        'Luban' { Set-LubanIntegration }
    }
    # A generated built-in package is target/version specific. Never reactivate old output.
    if (!$install -and $Module -in @('Wwise','HybridCLR')) {
        $builtPackage = if ($Module -eq 'Wwise') { 'AudioPackage' } else { 'CodePackage' }
        foreach ($suffix in @('', '.meta')) {
            $built = Join-Path $assets ("StreamingAssets/yoo/" + $builtPackage + $suffix)
            if (Test-Path -LiteralPath $built) { Move-ModulePath $built (New-ModuleStagePath) }
        }
    }
    $entries[0].Enabled = $install
    Set-ModuleJson $moduleConfig $configuration
}
Write-Output "Project module configuration updated: $Module = $install"
exit 0
