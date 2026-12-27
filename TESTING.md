# Flight and multiplayer checklist

Version 0.3.0. Offline tests passed with simulated data. Complete these checks in the game before requesting a NOMNOM listing.

- [ ] Compare heater, wingtip, rocket rail and auxiliary groups with Compatibility.tsv. Confirm internal racks stay inside and external racks stay outside. Test a lightweight bay with no suitable donor.
- [ ] Try SkipGroups, ExtendedStations off, and one exact UseStationLimitGroups entry after checking its positive mass limit. Restart each time. Check linked mounts, doors, release, rearming and visual separation.
- [ ] Hover over an Undertow DCB200 or DCB500, then a complete missile. Check the text fallback, return of normal stats and absence of DisplayInfo exceptions. Repeat with Planner disabled.

- [ ] Open and close the planner twice, switch airbases, respawn, and exit to the map. Verify the panels disappear. Check the game UI at your normal scale.
- [ ] Compare owned, reserved, supply, availability, rank, purchase value and warning indicators against the original menu. Try an unavailable aircraft.
- [ ] Test one stock and one modded aircraft. Page through both rows, check maximum per mount against the dropdown, and try two racks of the same weapon. Selecting a family alone must leave the preview unchanged.
- [ ] Verify matching quantities after splitting and linking stations. Check blocked stations, clearing, preset changes, rearming and cargo. Check the fallback for a missing description. If a new combination fails to release or leaves a model attached, record the aircraft, station and mount IDs.

- [ ] Save a baseline loadout. Disable both older plugins. Launch with default settings and confirm the report is generated without new options.
- [ ] Opt in as host. Log the plan ID, aircraft ID, station index and mount ID. Check the stock selector, a modded aircraft and a disabled aircraft.
- [ ] Check Session.txt for ACTIVE in the mission. Hover over new options and watch for the failing mount ID in the BepInEx log. After leaving the game, confirm the status retains the activation history.
- [ ] With ordinary matching, spawn, release each round, inspect both sides and bay doors, rearm and reload. Repeat with one trial rack at a time. Verify the model disappears, the HUD count changes once per release and the AI retains its original choices.
- [ ] Compare a known working capacitor and jammer against a newly supported aircraft. Check power, rearming, removal and respawn. Check Skua separately after saving.
- [ ] In a private Steam session compare the host and friend's plan IDs. Verify matching loadouts, late joins and remote views. Confirm a different plan, absent host plugin, disabled host, expired marker and a non-friend all give the client standard choices. Check leaving and joining another session without restarting.
- [ ] Try a saved adapted loadout with the host disabled. If the game restores any unsupported equipment, remove that preset and report the issue before public play.
- [ ] With the game closed, disable a donor pack. Restart and check that its choices are gone. Restore the pack and check for duplicates.
- [ ] To roll back, restore a standard loadout, exit and disable ULRML. Re-enable older plugins only after ULRML is disabled.

For a bug report include game and plugin versions, pack list, host or client role, exact station and mount IDs, symptoms and relevant log lines. Remove personal paths and player details.

## Registry review

Check [NOMNOM policy](https://github.com/KopterBuzz/NOMNOM#mod-submission-acceptance-policy) and [manifest instructions](https://github.com/KopterBuzz/NOMNOM/blob/main/Docs/SCHEMA.md). Confirm the released DLL digest matches ULRML.json and the source tag builds the same functionality. Submit only the manifest to `modManifests/ULRML.json` on a fork, then open a pull request against main. Explain the host opt-in, Steam friend check, optional packs and AI assistance. Keep the asset name ULRML.dll for later releases.
