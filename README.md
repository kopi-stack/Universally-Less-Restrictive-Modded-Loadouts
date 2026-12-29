# Universally Less Restrictive Modded Loadouts

**ULRML 0.4.0 | Nuclear Option 0.35.4 | Experimental build**

ULRML shares existing racks between eligible aircraft. It adds no new weapon IDs or ammunition. This version removes the custom hangar planner. Aircraft selection, preview and equipping use the game's original controls.

## Install and first run

1. Close Nuclear Option. Use BepInEx 5 and Blueprinter 2.2.2. Disable standalone **MoreLoadouts**, **MWCMA** and **Universal EA**. ULRML includes adapted fitting code and declares these three plugins incompatible.
2. Keep a backup of your current DLL outside the plugins folder. Replace it with one copy of **ULRML.dll** under BepInEx/plugins. In NOMM, import the DLL as a local mod. The source folder, test code and old plugins do not need to be installed.
3. Start the game. Allow time for the initial fit scan, especially with many aircraft packs. Check **BepInEx/config/ULRML/Session.txt** for progress. If you opened the loadout menu before the scan finished, close and reopen it.
4. In **BepInEx/config/ulrml.loadouts.cfg**, set **EnableWhenHosting = true** under **[Session]** for solo and local hosting. Restart after changes. Existing host preferences carry over. New installations default to off. **[General] AuditOnly = true** generates the report without applying additions or menu patches.
5. Use a private mission and a disposable preset first. Check doors, firing, model removal and rearming before sharing a loadout.

Older [Hangar] planner settings have no effect. There are no new keybinds. Use [NativeMenu] SafeTooltips for incomplete projectile descriptions.

## Native weapon list

- Extra weapons appear after original choices when the game exposes its normal sort method. A max label shows the largest quantity for that weapon family in the dropdown before neighbour checks. It is per mount. Linked stations can equip several mounts.
- Press the hide control beside an addition, then confirm after a brief pause. Set **ShowHidden = true**, restart and use the restore control to bring it back. These preferences are local to the player and stored in **BepInEx/config/ULRML hidden weapons.txt**.
- **BlockTouching** checks nearby stores on supported graphical clients. Grey choices identify a clash. A new mirrored selection that clashes may be cleared when the game saves the selection. Existing original combinations are preserved. **CapacityHints**, **BlockTouching** and **SafeTooltips** default to true.

## Profiles and stations

Set **Profile** in [Matching]. Each [Aircraft.ID] section can inherit the global choice or set its own profile.

| Profile | Behaviour |
| --- | --- |
| Realistic | Adds donor-use, placement and role checks. Disables experimental count, mass and role overrides. |
| Balanced (default) | Retains ULRML role and rack checks. Rejects size, launch-direction and mesh conflicts. Allows selected experiments with real racks. |
| Unrestricted | Experimental. Relaxes ordinary mod aircraft role matching and tries one higher count bracket. Reports detected physical conflicts as warnings. AI access is disabled for this aircraft. |

All profiles require a registered mount, usable hardpoints and an available shape result. The declared station mass limit and configured count ceilings remain in force. Heater bays, rails and other extended groups retain role checks. Fixed equipment, cargo, hooks, strategic weapons and stations without a useful reference stay excluded. The F-4E Phantom has its own spawn validator and is skipped by default. **TryPhantom** opts into experimental matching there.

### Common settings

| Section | Setting | Effect |
| --- | --- | --- |
| Matching | StockWeapons | Allows additions on stock aircraft. Defaults off |
| Matching | IncludeStockRacks | Adds eligible game racks to the donor pool. Defaults off |
| Matching | IncludeLegacySAMs | Allows supported legacy air_tyen mounts. Defaults off |
| Matching | MaxNewOptionsPerGroup | Caps weapon choices after fit checks. Defaults to 24. Electronic equipment is separate |
| Matching | AllowAI | Allows compatible additions for AI. Defaults off. The host runs AI selection |
| General | ExcludeAircraft | Comma-separated exact aircraft IDs |
| Filters | ExcludeMounts | Comma-separated mount IDs to exclude globally |
| Filters | AdditionalModAircraft / AdditionalModMounts | Explicit IDs for packs loaded before the initial catalogue snapshot |
| Stations | InternalBays / ExternalPylons | Enables each station category |
| Equipment | Capacitor / FullSizeExternalJammer | Enables supported equipment when its definitions and components are present |

### Per aircraft

| Setting | Effect |
| --- | --- |
| Enabled / Weapons / Electronics | Enable the adapter and its two categories separately |
| ExtendedStations | Includes heater and side bays, rail, fuselage, auxiliary and unfamiliar conventional weapon groups |
| SkipGroups | Comma-separated group numbers to leave alone, such as 1,3 |
| SameRoleGroups | Additional group numbers or * for eligible same-role matching without a shared mount ID |
| UseStationLimitGroups | Exact group numbers for a heavier candidate up to a positive declared limit. No effect without a declared limit |
| AutoFitRacks | Optional in Balanced. Tests larger existing rack sizes up to the ceilings, within mass and physical limits |
| TrialLargerRacks | Tries one count bracket above existing evidence |
| ApproveLarger | Comma-separated groupIndex:mountID pairs above the usual count. Physical checks still apply in Balanced |
| Block | A mount ID or groupIndex:mountID. Blocks take priority |
| OverrideRestrictions | Relaxes shared rack and role checks on ordinary mod aircraft groups. The aircraft's own plugin may still reject the choice |
| PylonMax / BayMax | Maximum rounds per mount, up to 8 external and 50 internal. Zero stops weapon additions for that type |

Example for testing larger racks on one aircraft. Edit its existing section after the first scan.

```ini
[Aircraft.UT_Angler]
Profile = Balanced
AutoFitRacks = true
```

The adapter checks power and component requirements for Aryx jammer pods, the stock jammer and the Primrose capacitor. The capacitor needs its original pack and both attach/remove hooks. No equipment pack is bundled. Extended groups receive weapons only.

## Reports and cache

**BepInEx/config/ULRML/Compatibility.tsv** shows additions, limits, rejected pairs, warnings and review-only candidates. A proposed choice becomes usable only after session activation. Check the applied count in **Session.txt**.

**BepInEx/cache/ULRML-fit-040.txt** stores completed fit decisions. Close the game and remove this cache to force a fresh scan after an aircraft model or animation change. Cache fingerprints cannot detect every possible geometry change. Interrupted scans may need to repeat work. Flight testing remains necessary. Mesh sampling and estimated positions for moving parts cannot prove clean separation, prevent all clipping or repair an aircraft's own release logic.

## Multiplayer

Use matching plugins, content packs and settings. Steam friends mode remains the default. Opted-in hosts share a plan digest and timestamp through Steam Rich Presence. A supported friend client requires a fresh matching plan before enabling additions.

**RequireMatchingPeers = true** under [Session] opts into an experimental alternative on both host and clients. It compares the protocol and effective plan during joining. Enabled hosts refuse clients without a matching response, including peers still scanning. Wait for both scans before joining. This is a compatibility check. It does not authenticate mod contents. It does not continuously renegotiate during an ongoing session. Restart the session after changing packs.

Dedicated batch-mode servers require both **EnableWhenHosting** and **RequireMatchingPeers**. A graphics-free server needs a copy of the matching ULRML cache generated on a graphical client with identical content. Uncached combinations are skipped. Live neighbouring geometry checks require graphics. Leave AI additions off for headless sessions.

## Build, testing and credit

Run **build.ps1** with PowerShell 7.4 or later and the game installed. The script uses the bundled Roslyn compiler and local game assemblies. Use **-Game** for a custom game path. **test.ps1** runs synthetic tests on Windows with PowerShell 7 and the .NET Framework compiler. See [TESTING.md](TESTING.md) for live checks.

This AI-assisted project adapts code from [Echocean20/MoreLoadouts v1.6.0](https://github.com/Echocean20/MoreLoadouts/tree/v1.6.0), commit f79cf5f6fb9781cc660c3c0238d5f6d9e4dcca94. The adapted fitting, native menu, AI, caching and network code is covered by the [MIT notice](Fitting/LICENSE), also embedded in the DLL as ULRML.MoreLoadouts.LICENSE. Preserve the notice when redistributing.

[Download ULRML 0.4.0](https://github.com/kopi-stack/Universally-Less-Restrictive-Modded-Loadouts/releases/download/v0.4.0.0/ULRML.dll) | [Third-party notices](THIRD_PARTY_NOTICES.md)
