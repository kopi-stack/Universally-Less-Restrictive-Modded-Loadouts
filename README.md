# Universally Less Restrictive Modded Loadouts

**ULRML 0.1.1 · Nuclear Option 0.35.4 · Experimental**

One BepInEx 5 plugin for mod weapons, multi-store racks, radar jammers and capacitors. Build a makeshift electronic attack aircraft or try weapons from another pack without editing the original mods.

[Download the test DLL](https://github.com/kopi-stack/Universally-Less-Restrictive-Modded-Loadouts/releases/download/v0.1.1.0/ULRML.dll) · [Test checklist](TESTING.md) · [Report a problem](https://github.com/kopi-stack/Universally-Less-Restrictive-Modded-Loadouts/issues)

> **Test build.** Compiled against local game assemblies and tested with simulated aircraft, racks and Steam sessions. Live flight, save handling and multiplayer are unverified. Start in a private test mission with a disposable loadout.

## Changes in 0.1.1

- **Session.txt** in `BepInEx/config/ULRML/` distinguishes applied options from proposals. Look for **Active during this run=True** after exiting. The current status returns to INACTIVE on normal shutdown.
- Inactive sessions leave the AI weapon choices alone. Waiting for Blueprinter or a session is logged as information. A disabled host gets an explicit setup message.
- The adapter skips new choices that lack the projectile components the stock hangar tooltip reads. Check **tooltip risk** in the report. If hovering still fails, look for **Hangar DisplayInfo failed for** in the BepInEx log. This diagnostic preserves the original exception and leaves existing pack options intact.
- The plugin restores its edits on quit and avoids calling a stopped Steam client. Everyone in the test session should use the same version.

## Install

1. Close the game. Replace any older ULRML DLL and keep only one copy. Existing ULRML settings carry over. Disable **MWCMA** and **Universal EA Loadouts** in your mod manager. ULRML declares both incompatible. Keep your old configs for rollback.
2. Use BepInEx 5 and Blueprinter 2.2.2. Put **ULRML.dll** in `BepInEx/plugins/ULRML/` or import that file through NOMM. Leave your aircraft and weapon packs installed separately.
3. Start the game, wait for Blueprinter to finish, then exit. Read `BepInEx/config/ULRML/Compatibility.tsv` to see proposed choices and group numbers.
4. In `BepInEx/config/ulrml.loadouts.cfg`, set **EnableWhenHosting = true** under **[Session]** for a local host, including solo. Restart. Check `BepInEx/LogOutput.log` for **ULRML active**. If the game does not establish a local host, the plugin only proposes changes.

The first scan runs with host changes off. A client with matching settings can still follow an enabled friend. Use **AuditOnly = true** to prevent all changes even when joining a friend. No keybinds are added.

## Choose aircraft and equipment

ULRML reads the current Blueprinter catalogue on launch. Change packs with the game closed. New definitions can qualify without a plugin update. A weapon needs a registered mount already offered on a suitable donor aircraft. Unusual stations, bespoke launchers, missing packs and some early-loading definitions may be skipped.

| Setting | Effect |
| --- | --- |
| Aircraft section → Enabled | Turns all ULRML changes on or off for that aircraft |
| Weapons / Electronics | Controls the two features separately |
| OverrideRestrictions | Relaxes common-rack and weapon role checks on a mod aircraft. Defaults off |
| TrialLargerRacks | Tries one higher count bracket, subject to mass limits. Defaults off |
| PylonMax / BayMax | Caps rounds per new weapon mount at 8 outside and 50 inside. Zero stops new weapons on that station type |
| Block | Rejects a mount ID everywhere on that aircraft or just one group using `index:mountID` |
| ApproveLarger | Allows specific group and mount pairs above the original count. Use only after inspection |
| Matching → StockWeapons | Extends mod weapons to stock aircraft. Defaults off |
| Matching → MaxNewOptionsPerGroup | Limits menu choices, independently of round count |
| Filters → ExcludeMounts | Suppresses ULRML additions by exact mount ID across aircraft |

Edit the generated section rather than duplicating it. This example lets the Angler try larger racks while keeping the conservative role checks.

```ini
[Aircraft.UT_Angler]
Enabled = true
Weapons = true
Electronics = true
OverrideRestrictions = false
TrialLargerRacks = true
PylonMax = 6
BayMax = 12
```

For a row marked **review only**, copy just the pair before the space, for example `2:ExampleRack`, into ApproveLarger. Separate pairs with commas. Block wins over approval. Recheck group numbers after an aircraft update. All changes require a restart.

### How the rack estimate works

The adapter compares the donor's internal or external location, original shared choices, role, declared mass and ammo count. It checks the station mass limit when positive. With trials on, a two-round reference can suggest four, four can suggest six and six can suggest eight. A larger jump needs an exact approval. Matching uses original options, so additions cannot increase the next estimate.

**An ammo count is a clue, not a clearance test.** No mesh or door simulation is performed. A 50-round bay needs a real compatible 50-round donor. ULRML creates no rounds, new racks or weapon IDs. Group symmetry may multiply the number shown for a whole aircraft. Check release, rearming and other players' views. Block a combination if it clips or leaves a ghost model.

### Jammers and capacitors

Electronics work on eligible powered aircraft, including stock aircraft. The adapter checks for the stock external jammer, small external and internal pods from Aryx, and the P220 Primrose capacitor with its attach and removal hooks. Missing equipment is skipped. Existing aircraft power generation and jammer controls still matter.

**Override warning** — Enabling OverrideRestrictions can expose unsupported combinations, including Skua jammer candidates. It changes the choices offered in memory. A pack can still reject a selection during validation or reload. The adapter leaves mission rules, fixed equipment, nuclear weapon exclusions, network registration and third-party DLLs alone.

## Flying with friends

Use matching game, plugin, aircraft and weapon pack versions, plus the same loadout settings. The host must opt in. ULRML shares a timestamp and a SHA-256 digest of proposed additions through Steam Rich Presence. No config contents are sent. Friends must be able to see the marker. A remote client checks its connected Steam peer, friendship, marker age and the local plan before applying changes. This is an experimental compatibility check, not an anti-cheat system. Steam caching may delay activation or revocation by about a minute.

Non-friend clients, dedicated servers, unavailable Steam metadata and unmatched plans are unsupported. Compare the plan IDs in the reports. A host can still see options while a client is blocked. Avoid using added stores in a mixed session. NOMM installation alone does not synchronise these settings.

## Build and review

Use Windows PowerShell with the .NET Framework 4 compiler. Run `./test.ps1` for the offline suite and `./build.ps1 -Game 'D:\SteamLibrary\steamapps\common\Nuclear Option'` for a local build. Omit -Game for the default Steam directory. The build reads the game's managed assemblies and BepInEx and Blueprinter from the local installation. Only `ULRML.*.cs` is compiled into the release DLL. Test doubles live in `Test.*.cs`.

**AI-assisted development** — Generative AI contributed substantially to the code, tests, documentation and build. The source is available for review. No third-party game assets, binaries or mod content are included. This independent community project relies on Nuclear Option by Shockfront Studios, BepInEx, Harmony, Blueprinter by nikkorap and the Steamworks integration shipped with the game. Optional content belongs to the respective pack creators.

The [registry manifest](ULRML.json) is prepared for NOMNOM review. Its presence here does not mean the project is listed.
