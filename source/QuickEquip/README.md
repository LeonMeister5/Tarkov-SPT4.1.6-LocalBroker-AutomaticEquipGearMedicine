# LocalBroker QuickEquip

Right-click the LocalBroker ALPHA equipment kit and select **Quick Equip** to wear equipment and arrange supplies in pockets or the MK4A. Normal unpacking remains available. A failed server trial keeps the kit intact.

**SPT 4.1.6** | Client + server | Requires LocalBroker 1.6.2

QuickEquip 0.2.6 requires matching client and server updates. The server first delivers all 13 supplies in the newly equipped MK4A. The client then uses normal inventory moves into four 2x3 pockets. Wait for moves to finish before interacting with items. For other layouts or blocked cells only the injector is attempted in the rightmost numbered pocket. A blocked injector stays in the MK4A. Failed moves stop the sequence and leave successful moves in place. The box is consumed once the rig is delivered.

Edit `equipment-layout.json` in the installed server mod to change the fallback rig layout. Hotkey binding is handled separately by AutoHotkeys.

## Install

Requires Windows PowerShell and .NET 10 SDK. Close SPT, extract this repository, open PowerShell in its folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\Install.ps1 -SptRoot "D:\SPT" -ServerRoot "D:\SPT\SPT_Runtime"
```

Replace the example path(s) with your installation path(s). The script builds against your local game files and installs the mod.
