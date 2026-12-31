# Universally Less Restrictive Modded Loadouts

**ULRML 0.6.0 | Nuclear Option 0.35.4 | Airbase service test**

ULRML shares existing racks between eligible aircraft. It adds no new weapon IDs or ammunition. Aircraft selection, preview and equipping use the game's original controls. A compact panel adds payload information and named loadouts on the right side of the hangar.

## Resize the ULRML hangar panel

Use the minus and plus buttons beside the percentage to scale the panel by ten percentage points at a time. Click the percentage to reset it to 100%. For finer control, drag the **//** grip down and left to enlarge the panel, or up and right to shrink it. Drag the title area to move the panel. The rightmost button folds or expands the panel.

The preferred range is 70–160%. The displayed value reflects the available space, including after you change resolution. The panel restores the preferred scale when it fits again. The preference is stored locally in **[NativeMenu] PanelScalePercent** in **BepInEx/config/ulrml.loadouts.cfg**. The game does not need to restart for changes made using the buttons or grip. The preference does not enter the multiplayer plan.

### Station rows and preset window

With **[NativeMenu] TwoStationRows = true**, six or more visible stations wrap into two balanced rows. Four or five can wrap when a station has less than 170 units of width. Fewer than four stay in one row. The original layout stays in place for unsupported containers, insufficient space or an active Split Pylons menu. This does not split hardpoints, unlock paired pylons or change ammunition. A separate Hangar Presets installation can create another panel, so keep it disabled when using this window.

Point to a preset name to see stores, fuel and unresolved IDs in the payload card. Loading still uses one click and runs the full layout and clearance checks. The **Presets** header button collapses just the list. The arrow folds the whole window. Visible CNO-Evil flare, chaff and decoy rows reserve space without altering countermeasure settings. Your preferred panel percentage still applies after temporary size limits.

## Ground service

1. Use a private solo mission first. Set **[Session] EnableWhenHosting = true**, leave **AuditOnly** off, then wait for the scan to finish. **[Service] Enabled = false** disables the shortcut and service fire guards after restarting.
2. Park below 1 m/s with weight on a wheel inside a friendly operational airbase. Press **Ctrl + Shift + X** with chat closed. Each mission defines the radius around the base centre. The window shows this radius. A nearby supply vehicle is optional. Outside a base, the default mode still accepts a friendly resupply point in range.
3. **Quick Rearm** selects the current stores and estimates the price of missing rounds. **Quick Preset Swap** stages stores only. Unavailable IDs leave empty stations and a warning. Ambiguous IDs and changed layouts block confirmation. Manual changes use the left station list and right options. Click an option marked **[!]** for its reason.
4. Review the entire proposed loadout. Asterisks show changes. Check the estimated net cost or credit, supply mass and timer before confirming. **Cancel**, **Esc**, the shortcut or loss of application focus stops the pending job. By default, moving 0.5 m from the opening point, reaching 1 m/s, losing wheel contact, leaving the original service area or changing aircraft cancels service. Capture, shutdown or removal of the original base also cancels a base job. A changed quote requires fresh confirmation.
5. At a base, Quick Rearm reapplies the same conventional racks and swaps apply the proposed ones. The game's host loadout handler settles the change in value. The supply figure describes the mass of new ammunition. A base job does not consume truck inventory. At a supply point, top-ups use the game's rearm routine and swaps debit the supplier's capacity. Other mods or independent native rearming can affect final balances. Check ammunition and allocation afterwards.

The default timer uses four seconds plus three per changed station group, one per depleted ammunition group and one per 250 kg or fraction, up to 120 seconds of game time. No new client request protocol is enabled. Only the local host's aircraft can use this test build. Remote clients and dedicated servers cannot initiate service. Use matching builds, settings and packs for private tests. The host plan marker distinguishes this build from earlier 0.6.0 previews.

The ground window does not apply fuel or livery changes. Swaps involving cargo, troops or nuclear stores require the hangar. Nuclear replenishment stays with the game's own controls. Aircraft without detectable wheel compression, unsupported station layouts and some third-party racks may be unavailable. Once native replacement starts, a failing third-party hook can leave a partial change. Check the log and respawn if the stations are inconsistent.

## Service settings

Run the updated DLL once. With the game closed, edit the existing sections of `BepInEx/config/ulrml.loadouts.cfg`. Keep the other sections intact. Restart after editing.

```ini
[Service]
Enabled = true
Area = AirbaseOrPoint
MaxSpeedMps = 1
MovementToleranceMetres = 0.5
TimePercent = 100
WindowScalePercent = 0

[Service.Keybinds]
ToggleWindow = X + LeftShift + LeftControl
Cancel = Escape
QuickRearm =
QuickPresetSwap =
```

- **Area** accepts **AirbaseOrPoint** (base first, supply point fallback), **AirbaseOnly** or **PointOnly** (the previous behaviour). The game supplies the actual radius. Reopen the window to change service providers.
- **MaxSpeedMps** accepts 0.1 to 2.5. **MovementToleranceMetres** accepts 0.1 to 5. The aircraft must still be landed with weight on a wheel.
- **TimePercent** accepts 10 to 300. At 50, the wait halves, rounded up to whole seconds. Final time stays between 1 and 120 game seconds.
- **WindowScalePercent** follows your hangar at 0. Choose 70 to 160 to set a separate service window size, subject to space on screen.
- Put the main Unity key first. For example, `J + LeftAlt` binds Alt+J. Either side of Ctrl, Shift and Alt works. Extra modifiers prevent a match. Blank or `None` disables a key. Give each action a distinct binding.
- **QuickRearm** and **QuickPresetSwap** are optional shortcuts inside the open window. They select the refill or show the preset list. You still click to confirm. The game or other mods may also respond to a key.


## Changes in 0.5.0

### Older packs

**[Compatibility] AircraftAliases** defaults to true. ULRML observes Blueprinter hardpoint requests during loading. If a requested aircraft ID is absent, it looks for one installed ID differing only in case, spaces, hyphens or underscores. Exact names stay with Blueprinter. ULRML skips missing or ambiguous names and records them under **#compat** in Compatibility.tsv. Matching by spelling cannot guarantee that stations kept their original numbering.

A recovered request gives an existing donor rack priority within its role on the specified station. Balanced can use a same-role example for this request under normal mass and quantity limits. User exclusions, aircraft switches, existing fit policy and the per-group limit still apply. An alias in the report is a candidate. Look for **compatibility /** on the station row and check Session.txt to confirm the plan activated. This feature does not modify other packs, silence warnings, repair broken plugin code or substitute a different aircraft.

**SAMs for Aircraft 0.3.3**. Keep **[Matching] IncludeLegacySAMs** enabled if you want ULRML to borrow these racks. It remains off on fresh installations. The conventional Radar1 and Radar2 missile racks can now be identified separately from radar equipment. Nuclear variants stay excluded from sharing. The example F4EPhantom can resolve to F4E_Phantom. **[Aircraft.F4E_Phantom] TryPhantom** remains off by default because the aircraft can reject a loadout at spawn. Test changes in a private mission first.

### Presets and payloads

Select **Edit** on a visible row, change the pre-filled name and choose **Rename**. The cross cancels. Editing a local name preserves the stored payload, layout, fuel and livery even if the current preview is different. Legacy and Spiny labels are local aliases in **Presets.tsv.names**. The source file stays untouched. A changed imported loadout can appear under its original name again. Use the original name to remove an alias.

**[NativeMenu] CapacityHints** shows the largest listed count per mount at the top of the native hover description, including original choices. **HideDuplicatePayloads** defaults on. It collapses equivalent dropdown rows while retaining the underlying IDs for saved selections. Different mass, ammo, projectile or delivery details can justify multiple rows with similar labels. Turn the switch off and restart to inspect every row. Maximum quantities describe listed options and do not guarantee clearance beside another loaded station.

## Changes in 0.4.9

The first launch checks for usable 0.4.8 results. Keep the old cache while upgrading. Completed aircraft are now saved individually. The next launch reuses unchanged station and weapon combinations, including previous rejections. Store dimensions are saved separately. Changing a guide weapon can also affect the stations which use that weapon as a reference.

ULRML still enumerates the live catalogue, checks station options, model metadata and settings, and validates multiplayer IDs. It skips detailed triangle comparisons for recognised pairs. The scan yields between batches, uses at most three geometry workers and rechecks the catalogue while work is in progress. One large mesh read or a game asset cleanup can still take longer than a frame.

Look in BepInEx/LogOutput.log for **Weapon profiles**, **Fitting complete** and **Scan finished**. A scan step is one main-thread iteration. Elapsed scan time includes waiting for workers and other frames. It does not measure input latency. Separate missions can use the same plan until content changes.

## Changes in 0.4.8

Every preset has a red **Delete** button. Imported rows have a separate **Hide** or **Restore** button. The second line shows the source and fuel percentage. Check the source before confirming a deletion, especially if two entries have the same name.

- **Delete** followed by **Confirm** within five seconds removes a local save or deletes an import from ULRML. For imports ULRML records the source, aircraft and preset name in **BepInEx/config/ULRML/Presets.tsv.deleted** to prevent that section from being imported again. This also applies to future edits to the same section. The source mod's files remain intact.
- **Hide** moves an import to **Hidden**. Use **Restore** there to put it back. Deleted entries are excluded from both lists.
- To reset all imported deletions, close the game and move **Presets.tsv.deleted** out of the ULRML config folder. Previously hidden entries may still be under **Hidden**. This does not restore deleted local saves.

## Changes in 0.4.7

**AutoFitRacks is enabled by default in Balanced.** ULRML considers larger existing racks automatically. The configured round ceilings, mass checks, weapon roles, geometry checks, hidden entries and option cap still apply. A rack may pass one check and still be unavailable. The first scan can take longer while new combinations are measured. Keep your existing fit cache.

On the first enabled launch with an original 0.4.0 to 0.4.6 config where every stored AutoFitRacks switch is false, ULRML makes a backup beside the config named **ulrml.loadouts.cfg.pre-0.4.7.bak**. It enables those old switches once. Old configs with a mixture of true and false keep their choices. New aircraft start with the switch on. You can opt out per aircraft after upgrading. The Realistic and Unrestricted profiles keep their existing rules.

The scanner separates internal and external stores, checks reference racks in one pass and indexes hangar stations by aircraft. Repeated menu lookups reuse those indexes until the loadout plan changes. The preset file format is unchanged.

## Install and first run

1. Close Nuclear Option. Back up your Loadout Presets configs and disable the standalone **Loadout Presets** plugin in NOMM. Keep Cargo Manager Plus if you use it. Use BepInEx 5 and Blueprinter 2.2.2. Disable standalone **MoreLoadouts**, **MWCMA** and **Universal EA**. ULRML includes adapted fitting code and declares these three plugins incompatible.
2. Keep a backup of your current DLL outside the plugins folder. Replace it with one copy of **ULRML.dll** under BepInEx/plugins. In NOMM, import the DLL as a local mod. The source folder, test code and old plugins do not need to be installed.
3. Start the game. Allow time for the initial fit scan, especially with many aircraft packs. Check **BepInEx/config/ULRML/Session.txt** for progress. If you opened the loadout menu before the scan finished, close and reopen it.
4. In **BepInEx/config/ulrml.loadouts.cfg**, set **EnableWhenHosting = true** under **[Session]** for solo and local hosting. Restart after changes. Existing host preferences carry over. New installations default to off. **[General] AuditOnly = true** generates the report without applying additions or menu patches.
5. Use a private mission and a disposable preset first. Check doors, firing, model removal and rearming before sharing a loadout.

Older [Hangar] planner settings have no effect. Ground service uses Ctrl + Shift + X. Use [NativeMenu] SafeTooltips for incomplete projectile descriptions.

## Payload and presets

Drag the header to move the right-centre panel during the current hangar session. Use **−** to collapse it. It steps aside when the game's cargo manager opens. The layout uses the hangar font, dark alternating rows, green actions and amber warnings inspired by Cargo Manager Plus. Neither that plugin nor the old preset DLL is required.

- Hover a choice to preview it. Close the dropdown to return to the equipped selection. Use **<** and **>** to inspect other stations without changing their weapons. Scroll long descriptions independently. Author text takes priority, with a short fallback assembled from available weapon details.
- **Qty / Max** means the selected or previewed quantity and largest listed quantity **per mount**. The family uses the displayed name, role and nuclear/strategic flags. A pod without an ammunition count is one item. A linked pair can carry multiple mounts. Neighbour conflicts, mission limits or identical names used by separate packs can affect the practical maximum.
- Type in **Name / filter** to narrow the list. While you type, the game and NO_ChatUI see the input field as active during their chat hotkey checks. Click outside the box or finish editing to chat again. The caret uses the name field's font size and a padded viewport. **Save** captures all current station IDs, fuel fraction and livery key. Press Save again within five seconds to overwrite a same-name local entry. The small cross by the input clears the filter. Use **Delete** beside any preset, then **Confirm** on the same row within five seconds. Changing the filter, switching aircraft, scrolling to a different set of rows or collapsing the panel cancels the prompt. Deleting a save leaves the equipped loadout in place. For local saves, **Presets.tsv.bak** retains the previous file until the next local save or deletion.
- Scroll the list and click a row to apply it. **Undo** restores the previous selection once, including its fuel and livery when available. Reopening or changing aircraft clears Undo. Loading is manual. The panel never auto-applies a preset on spawn or edits a named save as you change the aircraft.
- Rows marked **Legacy** and **Spiny** come from the original config files. Load one and save under a name to make an editable local copy. Matching local and imported names can coexist. The percentage in each row is fuel. Use **Hide** to remove a Legacy or Spiny entry from your list. **Hidden** appears beside the preset count when an aircraft has hidden entries. Open it and press **Restore** to show one again. This preference lives in **Presets.tsv.hidden** beside the local saves. The original config files stay intact.
- **Missing weapons**. Selecting a local, Legacy or Spiny preset with unavailable or hidden racks opens a recovery prompt. Review the numbered stations. **Leave empty** clears the affected stations, even if they currently carry a weapon. **Keep current** leaves those stations as they are. Both choices apply the rest of the preset, including any intentionally empty stations, fuel and available paint. **Cancel** leaves the preview unchanged.
- **Undo** restores the previous selection. Recovery leaves the saved preset intact. Save a new copy under a different name to keep the revised loadout. If you want replacements, equip them before choosing the preset and use **Keep current**.
- The game must offer an empty option at each affected station for **Leave empty** to be available. If the unavailable stations change, review the updated selection before loading. Ambiguous IDs, station layout changes and blocked combinations still stop the load. If the game rejects a staged load, ULRML attempts to restore the preview. If a livery is unavailable, it keeps the current paint. Cargo mounts are included, while the cargo manifest remains under the game's cargo manager.

### Storage and compatibility

The first hangar opening reads **com.nikkorap.loadoutpresets.cfg** and **com.nikkorap.spiny.loadoutpresets.cfg** in BepInEx/config. Saved entries are matched by exact unit name and station index. Legacy files have no layout signature, so check the preview after a pack changes its station order. Unused trailing empty slots are allowed. Unsaved or incomplete entries are skipped. The original files remain untouched. Restart after editing them. With either standalone plugin loaded, only the integrated preset controls are withheld to avoid competing saves.

Local saves use **BepInEx/config/ULRML/Presets.tsv** with a previous-version **.bak** on replacement. Local entries use the aircraft ID and a layout check. Avoid editing the file while the game runs. The presets and UI preferences stay local. Keep the same ULRML version, aircraft, weapons and matching rules on multiplayer peers.

The **[NativeMenu]** switches **PayloadCard**, **PresetPanel** and **ReadLegacyPresets** default to true. Restart to apply changes. The list reuses six row objects regardless of preset count. Capacity tables are calculated by station when needed. Presets are read once per session and written only for explicit preset changes.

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
| AutoFitRacks | Enabled by default in Balanced. Tests larger existing racks within the configured limits |
| TrialLargerRacks | Tries one count bracket above existing evidence |
| ApproveLarger | Comma-separated groupIndex:mountID pairs above the usual count. Physical checks still apply in Balanced |
| Block | A mount ID or groupIndex:mountID. Blocks take priority |
| OverrideRestrictions | Relaxes shared rack and role checks on ordinary mod aircraft groups. The aircraft's own plugin may still reject the choice |
| PylonMax / BayMax | Maximum rounds per mount, up to 8 external and 50 internal. Zero stops weapon additions for that type |

To opt out on one aircraft, edit its existing section after the first scan and restart. Set TrialLargerRacks to false and clear ApproveLarger as well if you previously enabled those separate overrides.

```ini
[Aircraft.UT_Angler]
Profile = Balanced
AutoFitRacks = false
```

The adapter checks power and component requirements for Aryx jammer pods, the stock jammer and the Primrose capacitor. The capacitor needs its original pack and both attach/remove hooks. No equipment pack is bundled. Extended groups receive weapons only.

## Reports and cache

**BepInEx/config/ULRML/Compatibility.tsv** shows additions, limits, rejected pairs, warnings and review-only candidates. A proposed choice becomes usable only after session activation. Check the applied count in **Session.txt**. The report updates in the background and may briefly show the previous plan.

**BepInEx/cache/ULRML-profiles-049/** contains weapons.dat, an air-*.dat file for each aircraft with saved decisions, and a migration marker after a completed upgrade session. Keep ULRML-fit-040.txt in place through the first clean exit. Mod packs that register later in the same session can still reuse matching old entries. The files contain measurements and fit decisions, never models. A checksum failure discards the affected file. The game assembly and fitting rules form the cache revision. For Blueprinter registrations the mod uses the source name, declared version and available file size and modification time. Runtime-only changes rely on model, station and store metadata. Changes which preserve these properties, such as some vertex-only edits, can escape detection. Legacy imports can only match the information older builds saved.

For a clean rebuild, close the game and move both ULRML-profiles-049 and ULRML-fit-040.txt out of BepInEx/cache. Leave BepInEx/config/ULRML alone to preserve presets. Test unfamiliar combinations in flight. Geometry checks cannot guarantee clean separation.

## Multiplayer

Use matching plugins, content packs and settings. Steam friends mode remains the default. Opted-in hosts share a plan digest and timestamp through Steam Rich Presence. A supported friend client requires a fresh matching plan before enabling additions.

**RequireMatchingPeers = true** under [Session] opts into an experimental alternative on both host and clients. It compares the protocol and effective plan during joining. Enabled hosts refuse clients without a matching response, including peers still scanning. Wait for both scans before joining. This is a compatibility check. It does not authenticate mod contents. It does not continuously renegotiate during an ongoing session. Restart the session after changing packs.

Dedicated batch-mode servers require both **EnableWhenHosting** and **RequireMatchingPeers**. A graphics-free server needs the ULRML-profiles-049 folder generated on a graphical client with matching content and bundle timestamps. Uncached combinations are skipped. Live neighbouring geometry checks require graphics. Leave AI additions off for headless sessions.

## Build, testing and credit

Run **build.ps1** with PowerShell 7.4 or later and the game installed. The script uses the bundled Roslyn compiler and local game assemblies. Use **-Game** for a custom game path. **test.ps1** runs synthetic tests on Windows with PowerShell 7 and the .NET Framework compiler. See [TESTING.md](TESTING.md) for live checks.

This AI-assisted project adapts code from [Echocean20/MoreLoadouts v1.6.0](https://github.com/Echocean20/MoreLoadouts/tree/v1.6.0), commit f79cf5f6fb9781cc660c3c0238d5f6d9e4dcca94. The adapted fitting, native menu, AI, caching and network code is covered by the [MIT notice](Fitting/LICENSE), also embedded in the DLL as ULRML.MoreLoadouts.LICENSE. Preserve the notice when redistributing.
