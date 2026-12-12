param([string]$SptRoot = "$env:USERPROFILE\Desktop\SPT", [string]$ServerRoot = "")
$ErrorActionPreference = 'Stop'
if (!$ServerRoot) { $ServerRoot = Join-Path $SptRoot 'SPT_Runtime' }
$broker = Join-Path $ServerRoot 'user\mods\LocalBroker'
$quick = Join-Path $ServerRoot 'user\mods\LocalBrokerQuickEquip'
$game = $SptRoot
if (!(Test-Path (Join-Path $game 'BepInEx\plugins'))) {
    $game = (Get-ChildItem $SptRoot -Recurse -Directory -Filter BepInEx | Select-Object -First 1).Parent.FullName
}
$plugins = Join-Path $game 'BepInEx\plugins'
$dest = Join-Path "$env:USERPROFILE\Downloads" ('SPT-LocalBroker-Release-' + (Get-Date -Format yyyyMMdd-HHmmss))
$release = Join-Path $dest 'release'
function CopyRequired($from, $to) {
    if (!(Test-Path -LiteralPath $from -PathType Leaf)) { throw "Required file missing: $from" }
    New-Item -ItemType Directory -Path (Split-Path $to -Parent) -Force | Out-Null
    Copy-Item -LiteralPath $from -Destination $to -Force
}
$names = @('LocalBroker.dll','alpha-equipment.json','barters.json','kits.json','manual-prices.json','materials.json','medical-kit.json','omega-loadouts.json','prices.json','weapon-presets.json','weekly-missions.json')
foreach ($n in $names) { CopyRequired (Join-Path $broker $n) (Join-Path $release "user\mods\LocalBroker\$n") }
foreach ($n in @('LocalBrokerQuickEquip.dll','equipment-layout.json')) { CopyRequired (Join-Path $quick $n) (Join-Path $release "user\mods\LocalBrokerQuickEquip\$n") }
$client = @(Get-ChildItem $plugins -Recurse -File -Filter '*.dll' | Where-Object { $_.BaseName -match '^LocalBroker([. _-]?Client)?$' })
if ($client.Count -ne 1) { throw "Expected one LocalBroker client DLL, found $($client.Count). Check BepInEx plugins." }
$qe = @(Get-ChildItem $plugins -Recurse -File -Filter 'QuickEquipClient.dll')
if ($qe.Count -ne 1) { throw "Expected one QuickEquip client DLL, found $($qe.Count)." }
foreach ($dll in @($client[0],$qe[0])) {
    $relative = $dll.FullName.Substring($plugins.Length).TrimStart('\')
    CopyRequired $dll.FullName (Join-Path $release "BepInEx\plugins\$relative")
}
Copy-Item (Join-Path $PSScriptRoot 'README.md') $dest
Copy-Item (Join-Path $PSScriptRoot '.gitignore') $dest
Copy-Item (Join-Path $PSScriptRoot 'source') $dest -Recurse
# Export only our own client plugin source if ilspycmd is available.
if (Get-Command ilspycmd -ErrorAction SilentlyContinue) {
    $clientSrc = Join-Path $dest 'source\LocalBroker.Client'
    & ilspycmd -p -o $clientSrc $client[0].FullName
    if ($LASTEXITCODE -ne 0) { Write-Warning 'Client source export failed; release DLL is included.' }
} else { Write-Warning 'ilspycmd unavailable; client source not exported.' }
$zip = "$dest.zip"
Compress-Archive -Path (Join-Path $dest '*') -DestinationPath $zip -CompressionLevel Optimal
Write-Host "Release folder: $dest" -ForegroundColor Green
Write-Host "Release ZIP: $zip" -ForegroundColor Green
