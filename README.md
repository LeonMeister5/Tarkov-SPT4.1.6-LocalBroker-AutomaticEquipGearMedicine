# LocalBroker — SPT 4.1.6

Custom trader with ammunition barters, weapon and equipment kits, weekly OMEGA missions and optional QuickEquip.

## v1.2.0

- Eight BETA weapon kits, named by weapon and registered in caliber order.
- Added AKMN, AS VAL, MCX and AVT-40 kits.
- Native secure-container visuals: Kappa for equipment, Gamma for ALPHA weapons and Alpha for BETA weapons. BETA backgrounds are green.
- Additional LL1 ammunition exchanges: 7.62x39 BP, SP-6, .300 AP and 7BT1.
- Exchange 50 M80A1 or 100 AP SX for one GP coin; M80 is excluded.

## Installation

Close game and server. In the release archive, copy `release/BepInEx` to the game root and `release/user/mods` to the server root (normally `SPT_Runtime`). Replace existing files. Keep `LocalBrokerKitFootprints` alongside `LocalBroker`: it supplies the new crate visuals. QuickEquip is optional; its client and server components must be installed together. Back up profiles before changing mods.

Customize trades and kits using the JSON files in `user/mods/LocalBroker`. Hotkeys are handled separately by AutoHotkeys. Personal weapon-preset renaming is not part of the public release.

## Source

`source/` contains the maintained LocalBroker server source, QuickEquip source and the KitFootprints add-on source. The current LocalBroker repository is the active development baseline for SPT 4.1.6; the maintainer confirms that the locally running version was built from this codebase and has undergone repeated build and gameplay testing. `config-snapshot/` contains the exported configuration. The release exporter copies installed binaries rather than rebuilding them. No game assemblies or profiles are distributed.
