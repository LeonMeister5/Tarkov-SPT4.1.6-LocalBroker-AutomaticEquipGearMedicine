## LocalBroker v1.2.5 for SPT 4.1.6

- QuickEquip 0.2.6 delivers all 13 supplies in the MK4A first. The client then moves them into pockets through normal inventory operations. This fixes supplies appearing only after a relog.
- Four 2x3 pockets support the full layout. With other layouts or blocked cells, QuickEquip tries to place eTG-c in the first cell of the rightmost pocket. Unmoved supplies stay in the rig.
- ALPHA now includes one CALOK-B, two aluminum splints, two M67s and two reduced-delay F-1 grenades. Smoke grenades and standard F-1s are removed.

### Installation

Download **LocalBroker-SPT4.1.6-v1.2.5.zip** and verify it against the SHA-256 file. Close EFT and the server. Back up profiles and custom settings. Copy the contents of release/BepInEx into BepInEx and release/user/mods into SPT_Runtime/user/mods, replacing old files. Keep KitFootprints installed. Upgrade both QuickEquip DLLs and both equipment JSON files together. Wait until the pocket moves finish before moving items.

[AutoHotkeys v1.0.1](https://github.com/LeonMeister5/Tarkov-SPT4.1.6-AutoHotkeys/releases/tag/v1.0.1) is optional and distributed separately.
