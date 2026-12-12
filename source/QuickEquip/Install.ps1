param([string]$SptRoot = "$env:USERPROFILE\Desktop\SPT", [string]$ServerRoot = "")
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_UI_LANGUAGE = 'en-US'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
$OutputEncoding = [Console]::OutputEncoding
$root = $SptRoot
$server = if ($ServerRoot) { $ServerRoot } else { Join-Path $root 'SPT_Runtime' }
$mod = Join-Path $server 'user\mods\LocalBroker'
if (!(Test-Path (Join-Path $mod 'LocalBroker.dll'))) { throw 'LocalBroker not found' }
$core = Get-ChildItem $server -Recurse -File -Filter SPTarkov.Server.Core.dll | Select-Object -First 1
$dll = Get-ChildItem $root -Recurse -File -Filter Assembly-CSharp.dll | Where-Object { Test-Path (Join-Path $_.Directory.Parent.Parent.FullName 'BepInEx\core\BepInEx.dll') } | Select-Object -First 1
if (!$core -or !$dll) { throw 'Server or client references not found' }
$game = $dll.Directory.Parent.Parent.FullName
$bep = Join-Path $game 'BepInEx\core'
$src = $PSScriptRoot
& dotnet build (Join-Path $src 'server\QuickEquip.csproj') -c Release --nologo "-p:SptRefs=$($core.Directory.FullName)" 2>&1 | Tee-Object -FilePath (Join-Path $src 'server-build.log')
if ($LASTEXITCODE -ne 0) { throw 'Server build failed; no game files changed.' }
& dotnet build (Join-Path $src 'client\QuickEquipClient.csproj') -c Release --nologo "-p:GameManaged=$($dll.Directory.FullName)" "-p:BepCore=$bep" 2>&1 | Tee-Object -FilePath (Join-Path $src 'client-build.log')
if ($LASTEXITCODE -ne 0) { throw 'Client build failed; no game files changed.' }
$s = Join-Path $src 'server\bin\Release\net10.0\LocalBrokerQuickEquip.dll'
$c = Join-Path $src 'client\bin\Release\netstandard2.1\QuickEquipClient.dll'
if (!(Test-Path $s) -or !(Test-Path $c)) { throw 'Build output missing' }
$sd = Join-Path $server 'user\mods\LocalBrokerQuickEquip'
$cd = Join-Path $game 'BepInEx\plugins\LocalBrokerQuickEquip'
$backup = "$env:USERPROFILE\Downloads\LocalBroker-QuickEquip-Backup-$(Get-Date -Format yyyyMMdd-HHmmss)"
New-Item -ItemType Directory -Path $backup -Force | Out-Null
if (Test-Path (Join-Path $server 'user\profiles')) { Copy-Item (Join-Path $server 'user\profiles') $backup -Recurse }
if (Test-Path $sd) { Copy-Item $sd (Join-Path $backup 'server') -Recurse }
if (Test-Path $cd) { Copy-Item $cd (Join-Path $backup 'client') -Recurse }
New-Item -ItemType Directory -Path $sd,$cd -Force | Out-Null
Copy-Item $s $sd -Force
Copy-Item $c $cd -Force
Copy-Item (Join-Path $src "equipment-layout.json") $sd -Force
Write-Host "QuickEquip 0.2.3 installed. Backup: $backup" -ForegroundColor Green
