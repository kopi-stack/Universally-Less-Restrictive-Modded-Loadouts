# Flight and multiplayer checklist

Version 0.1.1. Offline tests passed with simulated data. Complete these checks in the game before requesting a NOMNOM listing.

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
