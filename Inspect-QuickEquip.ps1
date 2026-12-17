param([string]$SptRoot = "$env:USERPROFILE\Desktop\SPT")
& {
    $ErrorActionPreference = 'Stop'
    $server = Join-Path $SptRoot 'SPT_Runtime'
    $profiles = Join-Path $server 'user/profiles'
    $names = [ordered]@{
        '60098ad7c2240c0fe85c570a'='AFAK'
        '5e8488fa988a8701445df1e4'='CALOK-B'
        '5af0454c86f7746bf20992e8'='Splint'
        '5751a25924597722c463c472'='Bandage'
        '5755383e24597772cb798966'='Vaseline'
        '58d3db5386f77426186285a0'='M67'
        '67b49e7335dec48e3e05e057'='F-1 RD'
        '5c0e534186f7747fa1419867'='eTG-c'
    }
    $files = @(Get-ChildItem -LiteralPath $profiles -File -Filter '*.json' | Sort-Object LastWriteTime -Descending)
    if (!$files.Count) { throw 'No SPT profiles found.' }
    $n = 0
    foreach ($file in $files) {
        $n++
        try {
            $raw = [IO.File]::ReadAllText($file.FullName)
            if ($PSVersionTable.PSVersion.Major -ge 6) {
                $data = ConvertFrom-Json -InputObject $raw -AsHashtable
            } else {
                Add-Type -AssemblyName System.Web.Extensions
                $parser = New-Object System.Web.Script.Serialization.JavaScriptSerializer
                $parser.MaxJsonLength = [int]::MaxValue
                $data = $parser.DeserializeObject($raw)
            }
            $inv = $data["characters"]["pmc"]["Inventory"]
        } catch {
            Write-Warning "Profile $n could not be parsed."
            continue
        }
        if (!$inv.equipment -or !$inv.items) { continue }
        $worn = @($inv.items | Where-Object { $_.parentId -eq $inv.equipment })
        $pockets = @($worn | Where-Object { $_.slotId -eq 'Pockets' })
        $rig = @($worn | Where-Object { $_.slotId -eq 'TacticalVest' })
        $parents = @{}
        foreach ($item in $inv.items) { $parents[$item._id] = $true }
        Write-Host "Profile $n, saved $($file.LastWriteTime), active pockets=$($pockets.Count), rig=$($rig.Count)"
        $rows = foreach ($tpl in $names.Keys) {
            $counts = @{Pocket=0;Rig=0;Stash=0;Other=0;Orphan=0}
            foreach ($item in $inv.items) {
                if ($item._tpl -ne $tpl) { continue }
                $parent = $item.parentId
                if (!$parent -or !$parents.ContainsKey($parent)) { $counts.Orphan++ }
                elseif ($pockets._id -contains $parent) { $counts.Pocket++ }
                elseif ($rig._id -contains $parent) { $counts.Rig++ }
                elseif ($parent -eq $inv.stash) { $counts.Stash++ }
                else { $counts.Other++ }
            }
            [pscustomobject]@{Item=$names[$tpl];Pocket=$counts.Pocket;Rig=$counts.Rig;Stash=$counts.Stash;Other=$counts.Other;Orphan=$counts.Orphan}
        }
        $rows | Format-Table -AutoSize
        foreach ($item in $inv.items) {
            if ($item.parentId -and $pockets._id -contains $item.parentId -and $names.Contains($item._tpl)) {
                Write-Host "$($item.slotId) ($($item.location.x),$($item.location.y)) $($names[$item._tpl])"
            }
        }
    }
}
