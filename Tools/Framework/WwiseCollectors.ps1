function Update-WwiseCollectors([string]$text, [bool]$enabled) {
    $newline = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
    $settingsGroupPattern = '(?m)^    - GroupName: wwiseInitialization[ \t]*\r?\n(?:(?!^ {0,4}- )[^\r\n]*\r?\n)*'
    $audioPackagePattern = '(?m)^  - PackageName: AudioPackage[ \t]*\r?\n(?:(?!^ {0,2}- )[^\r\n]*\r?\n)*'
    $nativeGroupPattern = '(?m)(^    - GroupName: audio[ \t]*\r?\n(?:^      [^\r\n]*\r?\n)*?^      ActiveRuleName: )\w+'
    $defaultPackagePattern = '(?m)^  - PackageName: DefaultPackage[ \t]*\r?$'

    # 仅更新音频相关项，保留其他包与分组上的本地修改。
    if ([regex]::Matches($text, $nativeGroupPattern).Count -ne 1 -or
        [regex]::Matches($text, $defaultPackagePattern).Count -ne 1) {
        throw '无法识别唯一的 DefaultPackage 和 Unity 音频分组。'
    }
    $text = [regex]::Replace($text, $settingsGroupPattern, '')
    $text = [regex]::Replace($text, $audioPackagePattern, '')
    if (-not $enabled) {
        return [regex]::Replace($text, $nativeGroupPattern, '${1}EnableGroup')
    }

    $settingsGroup = @'
    - GroupName: wwiseInitialization
      GroupDesc: Wwise initialization settings
      AssetTags:
      ActiveRuleName: EnableGroup
      Collectors:
      - CollectPath: Assets/Wwise/ScriptableObjects/AkWwiseInitializationSettings.asset
        CollectorGUID:
        CollectorType: 0
        AddressRuleName: AddressWwiseInitializationSettings
        PackRuleName: PackSeparately
        FilterRuleName: CollectAll
        AssetTags:
        UserData:
'@
    $audioPackage = @'
  - PackageName: AudioPackage
    PackageDesc: Wwise raw audio content
    EnableAddressable: 1
    SupportExtensionless: 1
    LocationToLower: 0
    IncludeAssetGUID: 0
    AutoCollectShaders: 0
    IgnoreRuleName: RawFileIgnoreRule
    Groups:
    - GroupName: wwiseAudio
      GroupDesc: Manifest and referenced platform banks and media
      AssetTags:
      ActiveRuleName: EnableGroup
      Collectors:
      - CollectPath: Assets/Res/WwiseAudio
        CollectorGUID:
        CollectorType: 0
        AddressRuleName: AddressWwiseAudio
        PackRuleName: PackRawFile
        FilterRuleName: CollectWwiseAudio
        AssetTags:
        UserData:
'@

    # 初始化设置跟随 DefaultPackage，Bank 与媒体单独进入 RawFile 包。
    $text = [regex]::Replace($text, $nativeGroupPattern, '${1}DisableGroup')
    $defaultPackage = [regex]::Match($text, $defaultPackagePattern)
    $nextPackage = [regex]::new('(?m)^  - PackageName: ').Match(
        $text, $defaultPackage.Index + $defaultPackage.Length)
    $settingsIndex = if ($nextPackage.Success) { $nextPackage.Index } else { $text.Length }
    if (-not $text.Substring(0, $settingsIndex).EndsWith("`n")) {
        $text = $text.Insert($settingsIndex, $newline)
        $settingsIndex += $newline.Length
    }
    $settingsGroup = ($settingsGroup -replace '\r?\n', $newline) + $newline
    $audioPackage = ($audioPackage -replace '\r?\n', $newline) + $newline
    return $text.Insert($settingsIndex, $settingsGroup + $audioPackage)
}

function Set-WwisePlayerSettings([bool]$enabled) {
    $audioPath = Join-Path $project 'ProjectSettings/AudioManager.asset'
    $playerPath = Join-Path $project 'ProjectSettings/ProjectSettings.asset'
    $audio = [IO.File]::ReadAllText($audioPath)
    $player = [IO.File]::ReadAllText($playerPath)
    $audioField = [regex]'(?m)(^  m_DisableAudio: )[01](?=[ \t]*\r?$)'
    $defineMap = [regex]'(?m)^  scriptingDefineSymbols:[ \t]*(?:\{\})?[ \t]*(?<newline>\r?\n)(?<entries>(?:^ {4}[^\r\n]*\r?\n)*)'
    if ($audioField.Matches($audio).Count -ne 1 -or $defineMap.Matches($player).Count -ne 1) {
        throw '无法定位 Unity 音频开关或编译符号设置。'
    }

    # 官方集成根据这组符号识别 SDK 版本，限定在项目支持出包的平台上新增。
    $wwiseDefines = @(
        'WWISE_ADDRESSABLES_23_1_OR_LATER'
        'WWISE_ADDRESSABLES_24_1_OR_LATER'
        'ADDRESSABLES_API_BREAK_AK_UTILITIES_WWISE_LOGGER'
        'WWISE_2024_OR_LATER'
    )
    $pendingTargets = @('Android', 'Standalone')
    $block = $defineMap.Match($player)
    $newline = $block.Groups['newline'].Value
    $entries = [Collections.Generic.List[string]]::new()
    $entryPattern = [regex]'^(?<prefix>    (?<target>[^:]+):[ \t]*)(?<value>[^\r\n]*)$'
    foreach ($line in ($block.Groups['entries'].Value -split '\r?\n')) {
        if ($line.Length -eq 0) { continue }
        $entry = $entryPattern.Match($line)
        if (!$entry.Success) { throw "无法识别平台编译符号：$line" }
        $target = $entry.Groups['target'].Value.Trim().Trim([char[]]@("'", '"'))
        $value = $entry.Groups['value'].Value
        $scalar = [regex]::Match($value, '^(?<quote>[''"]?)(?<defines>[A-Za-z0-9_; \t]*)\k<quote>(?<suffix>[ \t]*)$')
        if (!$scalar.Success) { throw "无法识别 ${target} 平台的编译符号：$value" }
        $symbols = @($scalar.Groups['defines'].Value.Split(';') | ForEach-Object { $_.Trim() } |
            Where-Object { $_.Length -gt 0 })
        $updated = $symbols
        if ($enabled -and $target -cin $pendingTargets) {
            $updated += @($wwiseDefines | Where-Object { $_ -cnotin $symbols })
            $pendingTargets = @($pendingTargets | Where-Object { $_ -cne $target })
        } elseif (!$enabled) {
            $updated = @($symbols | Where-Object { $_ -cnotin $wwiseDefines })
        }
        if ($updated.Count -eq $symbols.Count) {
            $entries.Add($line)
        } elseif ($updated.Count -gt 0) {
            $quote = $scalar.Groups['quote'].Value
            $entries.Add($entry.Groups['prefix'].Value + $quote + ($updated -join ';') + $quote +
                $scalar.Groups['suffix'].Value)
        }
    }

    if ($enabled) {
        foreach ($target in $pendingTargets) {
            $entries.Add("    ${target}: " + ($wwiseDefines -join ';'))
        }
    }
    $newBlock = if ($entries.Count -eq 0) {
        '  scriptingDefineSymbols: {}' + $newline
    } else {
        '  scriptingDefineSymbols:' + $newline + ($entries -join $newline) + $newline
    }

    # 由外层事务提交两份设置；回滚时一并恢复。
    $audioValue = [int]$enabled
    Set-ModuleText $audioPath ($audioField.Replace($audio, ('${1}' + $audioValue)))
    Set-ModuleText $playerPath ($player.Remove($block.Index, $block.Length).Insert($block.Index, $newBlock))
}
