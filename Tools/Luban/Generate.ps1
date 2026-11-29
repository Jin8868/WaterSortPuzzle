[CmdletBinding()]
param([switch]$DataOnly)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$repositoryRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$configurationRoot = Join-Path $repositoryRoot 'DesignData\Luban'
$unityProjectRoot = Join-Path $repositoryRoot 'UnityProj'
$moduleState = [IO.File]::ReadAllText((Join-Path $unityProjectRoot 'ProjectSettings/AlloyModules.json')) | ConvertFrom-Json
if (-not ($moduleState.Modules | Where-Object { $_.ID -eq 'Luban' -and $_.Enabled })) {
    throw 'Enable the Luban module before generating tables.'
}
$enumDefinitionGenerator = Join-Path $PSScriptRoot 'GenerateEnumDefines.ps1'
$lubanExecutable = Join-Path $PSScriptRoot 'Luban\Luban.exe'
$outputCodeDirectory = Join-Path $unityProjectRoot 'Assets\Scripts\Runtime\Generated\Config'
$outputDataDirectory = Join-Path $unityProjectRoot 'Assets\Res\Config\Luban'
if (-not (Test-Path -LiteralPath $enumDefinitionGenerator)) { throw "Enum generator not found: $enumDefinitionGenerator" }
Write-Output '[Luban] Generating enum definitions...'
& $enumDefinitionGenerator
if (-not (Test-Path -LiteralPath $lubanExecutable)) { throw "Luban CLI not found: $lubanExecutable" }
Write-Output '[Luban] Generating config code and binary data...'
$generationArguments = @('-t', 'client', '-d', 'bin', '--strict', '--conf', (Join-Path $configurationRoot 'luban.conf'), '-x', "outputDataDir=$outputDataDirectory")
if (-not $DataOnly) { $generationArguments += '-c'; $generationArguments += 'cs-bin'; $generationArguments += '-x'; $generationArguments += "outputCodeDir=$outputCodeDirectory" }
& $lubanExecutable @generationArguments
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if (-not $DataOnly) {
    # 保留生成代码原有格式，并让未安装 Luban 的 Unity 项目跳过这些类型。
    foreach ($sourceFile in Get-ChildItem -LiteralPath $outputCodeDirectory -Recurse -Filter '*.cs' -File) {
        $sourceText = [System.IO.File]::ReadAllText($sourceFile.FullName)
        $lineEnding = if ($sourceText.Contains("`r`n")) { "`r`n" } else { "`n" }
        if ($sourceText.StartsWith("#if ALLOYLUBAN$lineEnding", [System.StringComparison]::Ordinal)) { continue }
        if (-not $sourceText.EndsWith("`n")) { $sourceText += $lineEnding }
        $guardedSource = "#if ALLOYLUBAN$lineEnding$sourceText#endif$lineEnding"
        [System.IO.File]::WriteAllText($sourceFile.FullName, $guardedSource)
    }
}
Write-Output '[Luban] Generation completed.'
