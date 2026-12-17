param(
    [switch]$QuickEquipOnly,
    [switch]$UpdateRaidKey5,
    [string]$SptRoot = "$env:USERPROFILE\Desktop\SPT",
    [string]$BackupRoot = "$env:USERPROFILE\Downloads"
)
& {
    $ErrorActionPreference = 'Stop'
    Set-StrictMode -Version Latest
    $server = Join-Path $SptRoot 'SPT_Runtime'
    $mods = Join-Path $server 'user\mods'
    $config = Join-Path $PSScriptRoot 'config-snapshot'
    $job = Join-Path $BackupRoot ("LocalBroker-" + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
    $backup = Join-Path $job 'backup'
    function Assert-ServerClosed {
        if (Get-Process | Where-Object { $_.ProcessName -in @('EscapeFromTarkov','SPT.Server','SPTarkov.Server','SPTarkov.Server.Core') }) {
            throw 'Close EFT and SPT server before updating.'
        }
    }
    Assert-ServerClosed
    $files = [ordered]@{}
    $projects = [ordered]@{}
    $clientKey = 'BepInEx/plugins/QuickEquipClient.dll'
    if ($QuickEquipOnly) {
        $clients = @(Get-ChildItem -LiteralPath (Join-Path $SptRoot 'BepInEx/plugins') -File -Recurse -Filter QuickEquipClient.dll)
        if ($clients.Count -ne 1) { throw 'Expected one installed QuickEquipClient.dll.' }
        $managed = Join-Path $SptRoot 'EscapeFromTarkov_Data/Managed'
        $core = Join-Path $SptRoot 'BepInEx/core'
        foreach ($ref in (Join-Path $managed 'Assembly-CSharp.dll'),(Join-Path $core 'BepInEx.dll')) {
            if (!(Test-Path -LiteralPath $ref -PathType Leaf)) { throw "Missing client reference: $ref" }
        }
        $files[$clientKey] = Join-Path $job 'client/QuickEquipClient.dll'
        $projects['QuickEquip'] = 'QuickEquip/server/QuickEquip.csproj'
        $files['LocalBroker/alpha-equipment.json'] = Join-Path $config 'alpha-equipment.json'
        $files['LocalBrokerQuickEquip/equipment-layout.json'] = Join-Path $PSScriptRoot 'source/QuickEquip/equipment-layout.json'
        $files['LocalBrokerQuickEquip/LocalBrokerQuickEquip.dll'] = Join-Path $job 'QuickEquip/LocalBrokerQuickEquip.dll'
        $kit = Get-Content -LiteralPath $files['LocalBroker/alpha-equipment.json'] -Raw -Encoding UTF8 | ConvertFrom-Json
        $layout = Get-Content -LiteralPath $files['LocalBrokerQuickEquip/equipment-layout.json'] -Raw -Encoding UTF8 | ConvertFrom-Json
        foreach ($group in ($layout | Group-Object tpl)) {
            $entry = @($kit | Where-Object { $_.tpl -eq $group.Name })
            if ($entry.Count -ne 1 -or $entry[0].count -ne $group.Count) { throw "Kit/layout mismatch: $($group.Name)" }
        }
    } else {
        $projects['LocalBroker'] = 'LocalBroker/LocalBroker.csproj'
        $projects['KitFootprints'] = 'KitFootprints/KitFootprints.csproj'
        foreach ($name in 'kits.json','weapon-presets.json','barters.json') {
            $src = Join-Path $config $name
            $null = Get-Content -LiteralPath $src -Raw -Encoding UTF8 | ConvertFrom-Json
            $files["LocalBroker/$name"] = $src
        }
        $btc = '59faff1d86f7746c51718c9c'
        if (Select-String -LiteralPath $files['LocalBroker/barters.json'] -SimpleMatch $btc -Quiet) {
            throw 'Unexpected Bitcoin barter.'
        }
        foreach ($name in 'prices.json','manual-prices.json') {
            $path = Join-Path $mods "LocalBroker/$name"
            if (Test-Path -LiteralPath $path) {
                $price = (Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties[$btc]
                if ($null -ne $price -and $price.Value -ne 2500000) { throw "Conflicting Bitcoin price in $path" }
            }
        }
        $files['LocalBroker/LocalBroker.dll'] = Join-Path $job 'LocalBroker/LocalBroker.dll'
        $files['LocalBrokerKitFootprints/LocalBrokerKitFootprints.dll'] = Join-Path $job 'KitFootprints/LocalBrokerKitFootprints.dll'
    }
    $keyFile = 'BepInEx/config/local.autohotkeys.cfg'
    function Get-InstallPath([string]$name) {
        if ($name -eq $clientKey) { return $clients[0].FullName }
        if ($name -eq $keyFile) { return (Join-Path $SptRoot $name) }
        return (Join-Path $mods $name)
    }
    if ($UpdateRaidKey5) {
        if (!$QuickEquipOnly) { throw 'Use -UpdateRaidKey5 with -QuickEquipOnly.' }
        $cfg = Get-InstallPath $keyFile
        if (!(Test-Path -LiteralPath $cfg -PathType Leaf)) { throw "AutoHotkeys config missing: $cfg" }
        $text = [IO.File]::ReadAllText($cfg)
        $section = [regex]::Matches($text, '(?ms)^\[Hotkeys\][^\n]*\n.*?(?=^\[|\z)')
        if ($section.Count -ne 1) { throw 'Expected one AutoHotkeys section.' }
        $line = [regex]::Matches($section[0].Value, '(?m)^[ \t]*Key 5[ \t]*=[ \t]*([^\r\n]*)')
        if ($line.Count -ne 1) { throw 'Expected one Key 5 setting.' }
        $value = $line[0].Groups[1]
        $rd = '67b49e7335dec48e3e05e057'
        if ($value.Value.Trim() -eq '5a2a57cfc4a2826c6e06d44a') {
            $offset = $section[0].Index + $value.Index
            $updated = $text.Remove($offset, $value.Length).Insert($offset, $rd)
            $files[$keyFile] = Join-Path $job 'local.autohotkeys.cfg'
        } elseif ($value.Value.Trim() -ne $rd) {
            Write-Warning 'Custom or disabled Key 5 preserved.'
        }
    }
    foreach ($key in $files.Keys) {
        if (!(Test-Path -LiteralPath (Get-InstallPath $key) -PathType Leaf)) { throw "Existing installation missing $key" }
    }
    $refs = @(Get-ChildItem -LiteralPath $server -Filter SPTarkov.Server.Core.dll -File -Recurse |
        Where-Object { $_.FullName -notlike "$mods*" } |
        Where-Object {
            $dir = $_.DirectoryName
            (Test-Path -LiteralPath (Join-Path $dir '0Harmony.dll')) -and
            (Test-Path -LiteralPath (Join-Path $dir 'SPTarkov.DI.dll')) -and
            (Test-Path -LiteralPath (Join-Path $dir 'SemanticVersioning.dll'))
        })
    if ($refs.Count -ne 1) { throw "Expected one SPT reference directory, found $($refs.Count)" }
    $null = New-Item -ItemType Directory -Path $job
    if ($files.Contains($keyFile)) {
        [IO.File]::WriteAllText($files[$keyFile], $updated, [Text.UTF8Encoding]::new($false))
    }
    foreach ($project in $projects.Keys) {
        $csproj = Join-Path $PSScriptRoot "source/$($projects[$project])"
        $out = Join-Path $job $project
        dotnet build $csproj -c Release "-p:SptRefs=$($refs[0].DirectoryName)" -o $out
        if ($LASTEXITCODE -ne 0) { throw "Build failed: $project ($LASTEXITCODE)" }
    }
    if ($QuickEquipOnly) {
        $clientProject = Join-Path $PSScriptRoot 'source/QuickEquip/client/QuickEquipClient.csproj'
        dotnet build $clientProject -c Release "-p:GameManaged=$managed" "-p:BepCore=$core" -o (Join-Path $job 'client')
        if ($LASTEXITCODE -ne 0) { throw "Client build failed ($LASTEXITCODE). Installation unchanged." }
    }
    function Copy-Verified([string]$SourceFile, [string]$TargetFile) {
        $hash = (Get-FileHash -LiteralPath $SourceFile -Algorithm SHA256).Hash
        Copy-Item -LiteralPath $SourceFile -Destination $TargetFile -Force
        if ((Get-FileHash -LiteralPath $TargetFile -Algorithm SHA256).Hash -ne $hash) { throw "Hash mismatch: $TargetFile" }
    }
    Assert-ServerClosed
    foreach ($key in $files.Keys) {
        if (!(Test-Path -LiteralPath $files[$key] -PathType Leaf)) { throw "Missing output: $key" }
        $save = Join-Path $backup $key
        $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $save)
        Copy-Verified (Get-InstallPath $key) $save
    }
    Write-Host "Backup: $backup"
    $changed = @()
    try {
        foreach ($key in $files.Keys) {
            $changed += $key
            Copy-Verified $files[$key] (Get-InstallPath $key)
            Write-Host "Verified $key"
        }
    } catch {
        $failure = $_
        foreach ($key in $changed) {
            try { Copy-Verified (Join-Path $backup $key) (Get-InstallPath $key) }
            catch { Write-Warning "Restore $key manually from $backup. $_" }
        }
        throw $failure
    }
}
