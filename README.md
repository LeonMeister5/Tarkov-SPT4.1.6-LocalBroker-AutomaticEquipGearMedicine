# LocalBroker — SPT 4.1.6

Custom trader with ammunition barters, weapon and equipment kits, weekly OMEGA missions and optional QuickEquip.

## v1.2.6

- LL3 adds an MPX weapon kit for 150,000 RUB with one spare empty magazine.
- LL1 adds 60 AP SX → 110 PBP (7N31), matching the existing reverse exchange.
- Only three JSON files changed in the mod. See [upgrade and backup instructions](Release-v1.2.6.md).

## v1.2.5

- QuickEquip 0.2.6 delivers all 13 supplies in the MK4A first. The client then moves them into pockets through normal inventory operations. This fixes supplies appearing only after a relog.
- Four 2x3 pockets support the full layout. With other layouts or blocked cells, QuickEquip tries to place eTG-c in the first cell of the rightmost pocket. Unmoved supplies stay in the rig.
- ALPHA now includes one CALOK-B, two aluminum splints, two M67s and two reduced-delay F-1 grenades. Smoke grenades and standard F-1s are removed.

Update both QuickEquip components together. See [installation notes](Release-v1.2.5.md).

## v1.2.4

- The LL3 M60E6 Weapon Kit costs 350,000 RUB and contains an FDE M60E6 with an empty Capco 100-round box fitted and one spare empty box. The fifth BETA entry uses the new internal key BETA IX to preserve existing identifiers.
- ALPHA and BETA weapons share one descending caliber order. The equipment kit stays first.
- Bitcoin has a fixed 2,500,000 RUB buyback fallback. The voucher barter is removed.
- For an existing 4.1.6 installation with KitFootprints, close the game and server and run `Update-LocalBroker.ps1` with .NET SDK 10. It builds both server DLLs, backs up both DLLs and kits.json, weapon-presets.json and barters.json under Downloads, then replaces and verifies those five files. Local edits to these JSON files are replaced. To roll back, stop the game and server and copy the backup folder contents into SPT_Runtime/user/mods.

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
