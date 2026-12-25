# LocalBroker v1.2.6 for SPT 4.1.6

- LL3 MPX Weapon Kit costs 150,000 RUB. It follows AS VAL in caliber order. The MPX comes in full auto with the Baldr Pro enabled in mode 3, one empty magazine installed and one matching empty spare.
- LL1 now exchanges 60 AP SX for 110 9x19 PBP (7N31). The reverse trade remains available.
- Existing kit IDs, OMEGA weekly rewards including PKP, QuickEquip and binaries are unchanged from v1.2.5.

## Installation

Close EFT and the server. Back up profiles and mod settings first. For a stock v1.2.5 install, copy only `kits.json`, `weapon-presets.json` and `barters.json` from `release/user/mods/LocalBroker` to `SPT_Runtime/user/mods/LocalBroker`. The same files are available under `config-snapshot` in the source archive. This replaces local edits. Custom installs should merge the MPX kit, BETA X preset and PBP exchange, checking for key collisions first.

For a fresh installation use the full release ZIP. Copy the contents of `release/BepInEx` into the game’s BepInEx folder and `release/user/mods` into SPT_Runtime/user/mods. Keep KitFootprints installed. Install both QuickEquip components together if using QuickEquip. Restore the backups with the server stopped to roll back.

Checked offline against the previous configuration. In-game verification of the new kit and exchange is pending.
