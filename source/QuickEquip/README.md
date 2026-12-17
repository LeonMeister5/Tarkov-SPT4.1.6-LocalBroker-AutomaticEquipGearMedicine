# LocalBroker QuickEquip

Right-click the LocalBroker ALPHA equipment kit and select **Quick Equip** to wear equipment and arrange supplies in pockets or the MK4A. Normal unpacking remains available. Failed auto-equip keeps the kit intact.

**SPT 4.1.6** | Client + server | Requires LocalBroker 1.6.2

QuickEquip 0.2.5 defaults to 12 supplies in the MK4A and eTG-c in the stash. Direct pocket delivery is disabled by default after reports of missing items. The experimental planner uses four 2x3 pocket grids when available. The injector goes in the upper right of pocket 2 and the twelve supplies fill pockets 3 and 4. If the layout differs or is blocked, supplies use the MK4A and the injector goes in the first cell of the rightmost numbered pocket. If that cell is unavailable the injector stays in the stash. Existing items are never moved.

Edit `equipment-layout.json` in the installed server mod to change the fallback rig layout. Hotkey binding is handled separately by AutoHotkeys.

## Install

Requires Windows PowerShell and .NET 10 SDK. Close SPT, extract this repository, open PowerShell in its folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\Install.ps1 -SptRoot "D:\SPT" -ServerRoot "D:\SPT\SPT_Runtime"
```

Replace the example path(s) with your installation path(s). The script builds against your local game files and installs the mod.
