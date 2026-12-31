# Universally Less Restrictive Modded Loadouts

**ULRML 0.6.0 airbase service test** · Nuclear Option 0.35.4 · BepInEx 5 · Blueprinter 2.2.2 · Local test build

[Published 0.5.0 DLL](https://github.com/kopi-stack/Universally-Less-Restrictive-Modded-Loadouts/releases/download/v0.5.0.0/ULRML.dll) · [Setup and settings](GUIDE.md) · [Test checklist](TESTING.md) · [Published releases](https://github.com/kopi-stack/Universally-Less-Restrictive-Modded-Loadouts/releases)

ULRML lets compatible aircraft use more of the racks already installed in your game. Pick a weapon in the standard hangar, compare quantities for each mount and save a loadout for that aircraft. ULRML checks station limits and physical fit. It cannot guarantee that every combination will clear the airframe in flight.

## Change loadout while parked

In solo play or as the host pilot, park on your wheels below 1 m/s anywhere inside an operational friendly airbase. Outside a base, you can still park next to a friendly supply point. Press **Ctrl + Shift + X**. Choose **Quick Rearm**, **Quick Preset Swap** or a station. Review the proposed stores, price, supply and time, then confirm. Stay parked until complete. See the [service limits](GUIDE.md#ground-service) before first use.

Edit **[Service]** and **[Service.Keybinds]** in `BepInEx/config/ulrml.loadouts.cfg` after the first launch. See [service settings](GUIDE.md#service-settings) for area modes, keys, timing, movement and window size.

## Hangar and preset recovery

Crowded aircraft use two rows where the menu has room. Hover over a preset name for a read-only summary in the payload card. Click once to load. Use **Presets − / +** to hide or show just the list. Visible CNO-Evil countermeasure sliders are included when fitting the window.

Use **–** or **+** in the ULRML panel header, or drag the **//** corner at the bottom left. Click the percentage to reset to 100%. Drag the title to reposition. The panel remembers your preferred size on this PC. If space is tight, it fits the available canvas. The station layout uses the existing selectors and keeps their original order.

## Changes in 0.5.0

- Check uniquely renamed aircraft targets from older Blueprinter packs. Recognise conventional SAM Radar1 and Radar2 racks when legacy SAM sharing is enabled.
- Select **Edit** and **Rename** to change a preset name without capturing the current aircraft. Imported names stay local.
- Read maximum quantities in the native hover description and hide equivalent payload rows without removing any rack IDs.
- Spread donor scanning across frames. See [settings and limitations](GUIDE.md#changes-in-050).

ULRML saves weapon dimensions and fit results for each aircraft. Unchanged combinations skip detailed mesh checks on later launches. The game still needs to load its catalogue. Keep the old fit cache through your first session so late-loading packs can use it too. Compare the scan counters over two identical launches. See [cache behaviour and recovery](GUIDE.md#reports-and-cache).

## Install or upgrade

1. Close the game. Back up your existing DLL and presets outside the plugins folder. Disable standalone **MoreLoadouts**, **MWCMA**, **Universal EA** and **Loadout Presets** (including Spiny). Cargo Manager Plus can stay enabled.
2. Install one copy of **ULRML.dll** under `BepInEx/plugins` or import it as a local mod in NOMM. Keep BepInEx 5 and Blueprinter 2.2.2 installed.
3. Launch once to generate the config. For solo play or local hosting, close the game, set `EnableWhenHosting = true` in `[Session]` in `BepInEx/config/ulrml.loadouts.cfg` and restart. Hosting defaults to off on new installations.
4. Wait for the first scan to finish. Check `BepInEx/config/ULRML/Session.txt` and reopen the loadout menu if it was already open. The file `Compatibility.tsv` in the same folder explains why particular racks were rejected.

## In the hangar

- **Compare payloads.** Hover over a weapon for its description and maximum quantity per mount. Use the arrows on the card to inspect other stations. Missing descriptions use available weapon data.
- **Fit larger racks.** Balanced enables `AutoFitRacks` by default. You can opt out per aircraft. Upgrading an older all-off config may enable the switches once after making a backup. See the [migration notes](GUIDE.md#changes-in-047).
- **Save a preset.** Enter a name and select **Save**. A second click confirms an overwrite. If a local, Legacy or Spiny preset has missing weapons, review the station numbers. Choose **Leave empty** to clear those stations and load the rest, **Keep current** to preserve their current contents, or **Cancel**. **Undo** restores the previous preview.
- **Remove a preset.** Select **Delete**, then **Confirm** within five seconds. Check the source and fuel percentage if names match. For imported presets, deletion blocks future imports of that entry, including later edits. **Hide** and **Restore** are reversible. The original config is untouched. [Recovery details](GUIDE.md#changes-in-048)

## Playing with friends

Match the DLL, packs and settings. Wait for each player to finish scanning. Steam friends mode shares a plan digest and timestamp through Steam Rich Presence when hosting is enabled. Strict matching is optional for ordinary hosts. Read the [multiplayer guide](GUIDE.md#multiplayer) before setting up a dedicated server.

## Release history

Earlier builds are available for groups that need to stay on the same version.

| Version | Changes |
| --- | --- |
| [0.5.0](https://github.com/kopi-stack/Universally-Less-Restrictive-Modded-Loadouts/releases/tag/v0.5.0.0) | Adds preset renaming, native hover limits, duplicate filtering and compatibility checks for legacy aircraft IDs and SAM racks. |
| [0.4.9](https://github.com/kopi-stack/Universally-Less-Restrictive-Modded-Loadouts/releases/tag/v0.4.9.0) | Saves aircraft and weapon profiles, detects replaced mount IDs, writes reports in the background and logs scan timings. |
| [0.4.8](https://github.com/kopi-stack/Universally-Less-Restrictive-Modded-Loadouts/releases/tag/v0.4.8.0) | Adds Delete and Confirm to every preset row. Imported entries also have Hide and Restore. Source files from other mods stay intact. |
| [0.4.7](https://github.com/kopi-stack/Universally-Less-Restrictive-Modded-Loadouts/releases/tag/v0.4.7.0) | Enables AutoFitRacks by default in Balanced, reuses station lookups, fixes chat focus while typing and adds local preset deletion. Imported rows have Hide. |
| [0.4.5](https://github.com/kopi-stack/Universally-Less-Restrictive-Modded-Loadouts/releases/tag/v0.4.5.0) | Adds a payload card with descriptions and station limits, plus a scrollable preset panel with support for older saves. |
| [0.4.0](https://github.com/kopi-stack/Universally-Less-Restrictive-Modded-Loadouts/releases/tag/v0.4.0.0) | Uses the original hangar controls and checks the fit of existing racks. Removes the separate hangar planner. |

## Source and credits

See the [build guide](GUIDE.md#build-testing-and-credit), [test instructions](TESTING.md) and [release manifest](ULRML.json). The local preview manifest includes a SHA-256 checksum. The download link above points to 0.5.0. The 0.6.0 preview still needs in-game testing. Test individual racks and multiplayer compatibility before relying on a loadout.

This AI-assisted mod adapts fitting, menu, AI, caching and multiplayer code from [Echocean20/MoreLoadouts v1.6.0](https://github.com/Echocean20/MoreLoadouts/tree/v1.6.0). Its [MIT notice](Fitting/LICENSE) is also embedded in the DLL. Cargo Manager Plus inspired the panel styling. The preset reader supports Legacy and Spiny files. [Third-party notices](THIRD_PARTY_NOTICES.md)
