# LocalBroker QuickEquip

Right-click the LocalBroker ALPHA equipment kit and select **Quick Equip** to wear equipment and arrange supplies in fixed rig slots. Normal unpacking remains available. Failed auto-equip keeps the kit intact.

**SPT 4.1.6** | Client + server | Requires LocalBroker 1.6.2

Edit `equipment-layout.json` in the installed server mod to change the layout. Hotkey binding is handled separately by AutoHotkeys.

## Install

Requires Windows PowerShell and .NET 10 SDK. Close SPT, extract this repository, open PowerShell in its folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\Install.ps1 -SptRoot "D:\SPT" -ServerRoot "D:\SPT\SPT_Runtime"
```

Replace the example path(s) with your installation path(s). The script builds against your local game files and installs the mod.
