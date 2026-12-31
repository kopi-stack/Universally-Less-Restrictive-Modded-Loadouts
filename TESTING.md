# ULRML 0.6.0 airbase service test

## In-game checks still required

- [ ] Park an aircraft with no gear compression signal at a friendly base. Verify that the window opens and servicing succeeds without a wheel check.

- [ ] Launch once and check [Service] and [Service.Keybinds] in the existing config. Confirm existing hangar scale, presets and per-aircraft settings are retained.
- [ ] Park near the edge of a friendly airbase, far from supply trucks. Try a conventional swap and Quick Rearm independently. Check the quoted cost and the actual allocation. Verify nearby truck inventory stays unchanged.
- [ ] Check a disabled or captured base, an aircraft above the game’s landing threshold and a position just outside the base without a supply vehicle. Each must reject base servicing.
- [ ] Verify PointOnly restores the previous range check. Test AirbaseOnly next to a truck outside a base. Check the default mode allows that truck.
- [ ] Try a spare key combination and a 50 percent timer. Check right and left modifiers, chat focus, optional preset and refill keys, cancellation and mouse control.

- [ ] Compare a small aircraft and a crowded one at 80% and 100%. Verify all visible stations stay accessible, including the last odd station. Test symmetry, long dropdowns, cargo and aircraft switches. Disable TwoStationRows to compare.
- [ ] Check CNO-Evil with zero, two and three countermeasure rows. Change aircraft and window resolution. Check that sliders are clickable, that the preset window moves clear and that the preferred size returns.
- [ ] Hover local, Legacy and Spiny names. Check that the preview never changes stores. Select an unavailable rack and test both recovery options. Fold only the preset list and verify payload details remain.
- [ ] In a solo mission, fire a conventional round. Park near supply. Compare the rearm quote and balances before and after. Account for any automatic native rearming.
- [ ] Try a manual swap, a preset with a missing rack and a cheaper loadout. Check station models, quantities, firing, doors and supply. Verify no respawn and no unintended repair, fuel or livery changes.
- [ ] Cancel midway. Try moving, hovering, leaving range, losing the supplier and running out of funds. Confirm no ULRML charge before completion. Confirm cursor and firing recover after closing.
- [ ] In a private match, check the host pilot first. Confirm a remote client cannot start service and sees the host's new stores. Check both logs before expanding testing.

The ground service fixture uses simulated aircraft and supply points. The layout tests exercise spacing and scaling calculations. Unity rendering, live equipment behaviour, actual charges and network replication require the in-game checks above.

## Hangar sizing in game

- [ ] Verify the log shows ULRML 0.6.0. Use the minus and plus buttons to check readability and click the percentage to reset.
- [ ] Drag the lower-left grip in both directions. Ensure the panel follows the pointer and stays reachable when moved against each screen edge.
- [ ] Try a smaller window, then restore the original resolution. Fold and reopen the panel. Verify the scale is retained across aircraft and after restarting.
- [ ] Check the payload card, name field, scrolling, Edit, Hide, Delete and cargo manager at both size limits. Confirm resizing cannot accept a pending delete or overwrite.


## Offline

Run build.ps1 and test.ps1 from separate PowerShell 7 sessions. The build uses the installed game, BepInEx and Blueprinter. Simulated tests exercise station rules, quantity and mass limits, equipment, rollback, profile choices and peer decisions. Geometry tests exercise the production triangle grid and intersection code using synthetic data with translation-only transforms. The preview fixture runs the production preset transaction against simulated selectors, including missing local and imported stores, stale approvals, chat focus state and a failed refuel after the model update. These tests do not instantiate Unity or a live network.

## Missing rack recovery

- [ ] Open a preset with an unavailable rack on an occupied station. Check that the prompt shows the station and makes no changes. Test Cancel, Leave empty and Keep current for a local, Legacy and Spiny preset.
- [ ] Compare the valid weapons, intentionally empty stations, paint and fuel with the saved preset. Use Undo. Check that the source preset still contains the missing rack ID.
- [ ] Test several unavailable stations, a hidden rack, a changed availability list and a linked pair. Verify the panel refuses an ambiguous ID, an altered layout and a station with no legal empty option.

## 0.5.0 in-game checks

- [ ] Keep a spare preset with a different fuel level and livery from the active preview. Edit its name, including typing T. Cancel once, then rename, restart and load it. Confirm the original saved contents and chat focus.
- [ ] Rename an imported preset and verify its source config is untouched. Check Hide, Restore, Delete confirmation and Undo.
- [ ] Open a native and an expanded station. Compare the hover maximum with the largest listed quantity for that type. Test a single, a multi-rack, a blank description and an empty station.
- [ ] Check duplicate rows with the current choice selected, mouse and keyboard navigation, symmetry and a previously saved secondary ID. Reopen the list and compare with HideDuplicatePayloads disabled.
- [ ] Check the #compat lines with the installed packs. Verify aliases cannot bypass the Phantom opt-in, station block list, aircraft exclusions, nuclear exclusions or mass limits. Confirm SAM launch, separation and rearm in a private mission. A Blueprinter version warning can remain.

## Profile checks in game

- [ ] Keep the old fit file. Launch with the intended packs, wait for Fitting complete, and record the measured, reused, migrated and fully cached counts. Confirm the module activates during an opted-in solo session.
- [ ] Restart with the same packs. Expect fewer measurements or none if every fit was already cached. Compare the proposed counts, active count and digest. Compare the same mission and map settings.
- [ ] Quit during an incomplete scan, then confirm that already completed aircraft remain cached. Test one new aircraft and one changed rack separately. Verify affected stations are checked and unrelated profiles remain usable.
- [ ] Confirm deactivated mods vanish from the active menu and that returning to the menu and starting a second mission can reuse the same plan. Test live multiplayer only with matching builds.

## Upgrade checks

- [ ] Start with a copy of a 0.4.6 config where every AutoFitRacks entry is false. Check that the backup matches the original and that the upgraded entries are true.
- [ ] Disable AutoFitRacks on one aircraft and restart twice. Verify that the opt-out survives. Test a Realistic profile and confirm it still rejects larger racks.
- [ ] On a new Balanced aircraft compare the report with the displayed options. Confirm the mass limit, option cap and 8 external / 50 internal ceilings remain in force.
- [ ] Compare mirrored and split station lists after switching aircraft and returning to the hangar. Confirm no stale entries remain after disconnect.

## Hangar checks in game

- [ ] Create two spare presets. Press Delete, wait six seconds, and check that the button returns to Delete without removing anything. Arm one row and then another. Confirm only the second row, restart and verify the first remains and the equipped loadout did not change.
- [ ] On a test profile, filter for DEFAULT on an aircraft with Legacy and Spiny entries. Confirm both show Delete and Hide. Click Delete on each in turn and verify only the second is armed. Confirm it, reopen the hangar, restart and check the other DEFAULT is still available. Verify the original config files are unchanged.
- [ ] Hide one imported preset. Open Hidden, then Restore. Check that same-name rows from other sources and the original config files are unchanged.

- [ ] With NO_ChatUI enabled, type "Test Tango T" in Name / filter. Check both tap and hold on the chat key. Neither should open chat or toggle a panel. Click outside and verify that the regular chat shortcut works again. Repeat with stock chat.
- [ ] Inspect the caret when empty and when typing a long name at different UI scales. Check selection, scrolling to the end, and clicking back into the middle.
- [ ] Select an imported preset whose fourth weapon is unavailable. Verify the prompt leaves every station unchanged. Use **Keep current** and verify the fourth station stays equipped, the other stations follow the preset and Undo restores the original choices. Changing selection or typing a filter should cancel the prompt.

- [ ] Back up the legacy configs. With standalone Loadout Presets disabled, verify both sources appear only for the matching aircraft. Check that neither original config changes.
- [ ] At 1080p and your normal UI scale, try dragging, collapsing, wheel scrolling and typing. Check that filter typing does not activate hangar shortcuts. Open and close Cargo Manager Plus.
- [ ] Hover a stock weapon, an added rack with a count hint, a jammer, an empty station and a description-less payload. Compare Qty and Max with that station's listed choices. Close the dropdown, cycle stations and inspect long descriptions.
- [ ] Load a legacy row, undo, save a copy, restart, check paint and fuel, then try replace and delete confirmations. Verify plane switches clear undo and a missing pack never results in an unconfirmed partial load.
- [ ] Open a mission editor and a normal flight. Check that the panel only appears during aircraft selection.

## Private flight before multiplayer

- [ ] Keep one ULRML DLL. Disable standalone MoreLoadouts, MWCMA and Universal EA. Check LogOutput.log for 0.6.0 and patch errors.
- [ ] Wait for the first scan. Check Compatibility.tsv for expected rejections and Session.txt for the active count. Restart with identical packs and compare cached pair counts and plan ID.
- [ ] Confirm normal aircraft selection, no custom planner, correct native dropdown selection, hide / restore, quantity hints and recovery after hovering over Undertow DCB200 or DCB500.
- [ ] Try a heater bay, a tip rail and a conventional internal bay. Cycle gear, flaps and doors. Fire every store, check for residual models, then rearm and reload a disposable preset.
- [ ] Check a crowded adjacent pylon before and after removing a conflicting rack. Check mirrored and split stations. Confirm original options and blocked groups are preserved.
- [ ] Try the default AutoFitRacks setting on one aircraft. Compare approved counts with the physical racks and confirm that Realistic and Balanced still reject overlaps.
- [ ] Check the Phantom is skipped by default. Confirm the missing Primrose pack is reported without stopping the rest of the scan.
- [ ] Compare AI off and on in a graphical host session. Keep Unrestricted aircraft out of AI trials.
- [ ] Test two matching Steam friends, then a mismatched plan. Check withdrawal on disconnect and restoration of original options.
- [ ] In a separate private session enable RequireMatchingPeers on both ends. Confirm matching joins, refusal for missing or different plans and normal unmodified server behaviour.
- [ ] Test a dedicated batch-mode server with a matching cache. Verify missing cache entries are omitted and the host and client plan digests agree.
