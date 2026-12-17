param([string]$SptRoot = "$env:USERPROFILE\Desktop\SPT", [switch]$PackageOnly)
& {
    $ErrorActionPreference = 'Stop'
    Set-StrictMode -Version Latest
    $repo = 'LeonMeister5/Tarkov-SPT4.1.6-LocalBroker-AutomaticEquipGearMedicine'
    $tag = 'v1.2.5'
    $dir = Join-Path $env:USERPROFILE 'Downloads'
    $zip = Join-Path $dir "LocalBroker-SPT4.1.6-$tag.zip"
    $sha = "$zip.sha256"
    if (Get-Process | Where-Object { $_.ProcessName -in @('EscapeFromTarkov','SPT.Server','SPTarkov.Server','SPTarkov.Server.Core') }) { throw 'Close game and server first.' }
    function Invoke-ReleaseCli {
        & gh @args
        if ($LASTEXITCODE -ne 0) { throw "gh $($args[0]) $($args[1]) failed ($LASTEXITCODE)" }
    }
    $head = git -C $PSScriptRoot rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Cannot identify release commit.' }
    if (!$PackageOnly) {
        $account = Invoke-ReleaseCli api user --jq .login
        if ($account -ne 'LeonMeister5') { throw "Wrong GitHub user: $account" }
        $draft = Invoke-ReleaseCli release view $tag --repo $repo --json 'isDraft,targetCommitish,assets' | ConvertFrom-Json
        if (!$draft.isDraft -or $draft.targetCommitish -ne $head) { throw 'Expected matching unpublished draft.' }
    }
    foreach ($path in $zip,$sha) {
        if (Test-Path -LiteralPath $path) { Move-Item -LiteralPath $path -Destination "$path.$([guid]::NewGuid()).bak" }
    }
    & (Join-Path $PSScriptRoot 'Export-Release.ps1') -SptRoot $SptRoot -Version $tag
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
    "$hash  $(Split-Path $zip -Leaf)" | Set-Content -LiteralPath $sha -Encoding ASCII
    if ($PackageOnly) { return }
    $allowed = @((Split-Path $zip -Leaf),(Split-Path $sha -Leaf))
    foreach ($asset in $draft.assets) {
        if ($asset.name -notin $allowed) { throw "Unexpected draft asset: $($asset.name)" }
    }
    Invoke-ReleaseCli release upload $tag $zip $sha --repo $repo --clobber
    $verify = Join-Path $dir ("LocalBroker-check-" + [guid]::NewGuid())
    Invoke-ReleaseCli release download $tag --repo $repo --dir $verify
    foreach ($file in $zip,$sha) {
        $remote = Join-Path $verify (Split-Path $file -Leaf)
        if ((Get-FileHash -LiteralPath $remote).Hash -ne (Get-FileHash -LiteralPath $file).Hash) { throw 'Uploaded file mismatch. Draft remains unpublished.' }
    }
    Invoke-ReleaseCli release edit $tag --repo $repo --draft=false --latest
    $published = Invoke-ReleaseCli release view $tag --repo $repo --json 'url,isDraft,isPrerelease,assets' | ConvertFrom-Json
    if ($published.isDraft -or $published.isPrerelease -or $published.assets.Count -ne 2) { throw 'Check release status.' }
    Write-Host "Published $($published.url)" -ForegroundColor Green
    Write-Host "SHA256 $hash"
}
