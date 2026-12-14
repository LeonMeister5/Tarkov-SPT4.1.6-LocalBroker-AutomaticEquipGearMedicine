param([string]$SptRoot = "$env:USERPROFILE\Desktop\SPT", [string]$Version = 'v1.2.3')
$ErrorActionPreference = 'Stop'
$server = Join-Path $SptRoot 'SPT_Runtime'
$mods = Join-Path $server 'user\mods'
$plugins = Join-Path $SptRoot 'BepInEx\plugins'
$broker = Join-Path $mods 'LocalBroker'
$files = @('alpha-equipment.json','barters.json','kits.json','manual-prices.json','materials.json','medical-kit.json','omega-loadouts.json','prices.json','weapon-presets.json','weekly-missions.json')
$expected = @{'barters.json'='B5FBA5FDB99162A59A1E53518FA8FAD9ABB4CC41CF4B24C7E9FDDB9E3349CEA3'; 'kits.json'='DA20E564C40120FABF32956B808ADE88B4833377039DFA20A0586EACC2750E28'; 'weapon-presets.json'='B0025BCE292824A96FEE1516DCCA3337A835E4EBFCD51C0B2E357C8AF3494B33'}
if ($Version -in @('v1.2.1','v1.2.2','v1.2.3')) { $expected['omega-loadouts.json'] = 'C6EFE007BDF59BD6E1A9B0C5E69BBBEA13E832939486D5935F959D85779821B6' }
if ($Version -in @('v1.2.1','v1.2.2','v1.2.3')) { $expected['weekly-missions.json'] = 'AE7A1FC8A022673FDB61D6E1700D375BC392123AB4A8B95939CD70FFE32FEBE3' }
if ($Version -eq 'v1.2.2') { $expected['weapon-presets.json'] = 'D385A1FD492DE59F02FA34B4884A2A9991211238AF2313E30C285878C75502A2' }
if ($Version -eq 'v1.2.3') {
    $expected['weapon-presets.json'] = 'EA86AC8237F921D4B4D38756B80EFEC4C506A3824C69522F1841C8F8E1BAF5CE'
    $prices = Get-Content -LiteralPath (Join-Path $broker 'manual-prices.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $requiredPrices = @{'67446fdd752be02c220f27b3'=250000; '617fd91e5539a84ec44ce155'=55000; '618a431df1eb8e24b8741deb'=35000}
    foreach ($id in $requiredPrices.Keys) {
        if ($prices.PSObject.Properties[$id].Value -ne $requiredPrices[$id]) { throw "Incorrect installed price: $id" }
    }
    $installed = (Get-FileHash -LiteralPath (Join-Path $broker 'LocalBroker.dll')).Hash
    if ($installed -eq '4F74211FAB7990ECEAAFD7D25CEB499EEB80211653273FC7304DE8BE9F6E3F26') { throw 'Old Broker DLL still installed.' }
}
foreach ($n in $expected.Keys) {
    if ((Get-FileHash -LiteralPath (Join-Path $broker $n)).Hash -ne $expected[$n]) { throw "Installed $n does not match the latest update. Install all updates before exporting." }
}
$addon = Join-Path $mods 'LocalBrokerKitFootprints\LocalBrokerKitFootprints.dll'
if (!(Test-Path -LiteralPath $addon -PathType Leaf)) { throw "Installed addon missing: $addon" }
Write-Host "Packaging installed addon: $addon"
Get-FileHash -LiteralPath $addon
$zip = Join-Path "$env:USERPROFILE\Downloads" "LocalBroker-SPT4.1.6-$Version.zip"
if (Test-Path -LiteralPath $zip) { throw "Release archive already exists: $zip" }
$dest = Join-Path "$env:USERPROFILE\Downloads" ('LocalBroker-export-' + (Get-Date -Format yyyyMMdd-HHmmss))
$release = Join-Path $dest 'release'
function CopyRequired($from, $to) {
    if (!(Test-Path -LiteralPath $from -PathType Leaf)) { throw "Required file missing: $from" }
    New-Item -ItemType Directory -Path (Split-Path $to -Parent) -Force | Out-Null
    Copy-Item -LiteralPath $from -Destination $to -Force
    if ((Get-FileHash -LiteralPath $from).Hash -ne (Get-FileHash -LiteralPath $to).Hash) { throw "Copy verification failed: $to" }
}
foreach ($n in ($files + 'LocalBroker.dll')) { CopyRequired (Join-Path $broker $n) (Join-Path $release "user\mods\LocalBroker\$n") }
CopyRequired $addon (Join-Path $release 'user\mods\LocalBrokerKitFootprints\LocalBrokerKitFootprints.dll')
foreach ($n in @('LocalBrokerQuickEquip.dll','equipment-layout.json')) { CopyRequired (Join-Path $mods "LocalBrokerQuickEquip\$n") (Join-Path $release "user\mods\LocalBrokerQuickEquip\$n") }
$client = @(Get-ChildItem $plugins -Recurse -File -Filter '*.dll' | Where-Object { $_.BaseName -match '^LocalBroker([. _-]?Client)?$' })
$qe = @(Get-ChildItem $plugins -Recurse -File -Filter 'QuickEquipClient.dll')
if ($client.Count -ne 1 -or $qe.Count -ne 1) { throw 'Expected exactly one Broker and one QuickEquip client DLL.' }
foreach ($dll in @($client[0],$qe[0])) {
    $relative = $dll.FullName.Substring($plugins.Length).TrimStart('\')
    CopyRequired $dll.FullName (Join-Path $release "BepInEx\plugins\$relative")
}
foreach ($n in $files) { CopyRequired (Join-Path $broker $n) (Join-Path $PSScriptRoot "config-snapshot\$n") }
CopyRequired (Join-Path $mods 'LocalBrokerQuickEquip\equipment-layout.json') (Join-Path $PSScriptRoot 'source\QuickEquip\equipment-layout.json')
CopyRequired (Join-Path $PSScriptRoot 'README.md') (Join-Path $dest 'README.md')
if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -PathType Leaf) { CopyRequired (Join-Path $PSScriptRoot 'LICENSE') (Join-Path $dest 'LICENSE') }
Compress-Archive -Path (Join-Path $dest '*') -DestinationPath $zip -CompressionLevel Optimal
Get-FileHash -LiteralPath $zip
Write-Host "Release ZIP: $zip"
