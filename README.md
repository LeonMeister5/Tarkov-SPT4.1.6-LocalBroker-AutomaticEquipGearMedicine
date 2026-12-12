# LocalBroker

A custom trader for SPT 4.1.6 with barters, equipment kits, weekly missions and one-click equipment setup.

## Install

Close SPT. Extract `release/` into your SPT installation: copy `BepInEx` to the game root and `user/mods` to the server root. QuickEquip is optional.

Edit the JSON files in `user/mods/LocalBroker` to customize trades and kits. Edit `equipment-layout.json` in `LocalBrokerQuickEquip` to customize the rig layout. Hotkeys are handled separately by AutoHotkeys.

## Source

`source/` includes recovered LocalBroker server source and QuickEquip source. LocalBroker server source is a decompiled snapshot and is not guaranteed to rebuild. Client source exported locally is also decompiled.
