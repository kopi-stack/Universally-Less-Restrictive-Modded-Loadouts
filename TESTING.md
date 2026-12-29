# ULRML 0.4.0 verification

## Offline

Run build.ps1 and test.ps1 from separate PowerShell 7 sessions. The build uses the installed game, BepInEx and Blueprinter. Simulated tests exercise station rules, quantity and mass limits, equipment, rollback, profile choices and peer decisions. Geometry tests exercise the production triangle grid and intersection code using synthetic data with translation-only transforms. They do not instantiate Unity or a live network.

## Private flight before multiplayer

- [ ] Keep one ULRML DLL. Disable standalone MoreLoadouts, MWCMA and Universal EA. Check LogOutput.log for 0.4.0 and patch errors.
- [ ] Wait for the first scan. Check Compatibility.tsv for expected rejections and Session.txt for the active count. Restart with identical packs and compare cached pair counts and plan ID.
- [ ] Confirm normal aircraft selection, no custom planner, correct native dropdown selection, hide / restore, quantity hints and recovery after hovering over Undertow DCB200 or DCB500.
- [ ] Try a heater bay, a tip rail and a conventional internal bay. Cycle gear, flaps and doors. Fire every store, check for residual models, then rearm and reload a disposable preset.
- [ ] Check a crowded adjacent pylon before and after removing a conflicting rack. Check mirrored and split stations. Confirm original options and blocked groups are preserved.
- [ ] Try AutoFitRacks on one aircraft. Compare approved counts with the physical racks and confirm that Realistic and Balanced still reject overlaps.
- [ ] Check the Phantom is skipped by default. Confirm the missing Primrose pack is reported without stopping the rest of the scan.
- [ ] Compare AI off and on in a graphical host session. Keep Unrestricted aircraft out of AI trials.
- [ ] Test two matching Steam friends, then a mismatched plan. Check withdrawal on disconnect and restoration of original options.
- [ ] In a separate private session enable RequireMatchingPeers on both ends. Confirm matching joins, refusal for missing or different plans and normal unmodified server behaviour.
- [ ] Test a dedicated batch-mode server with a matching cache. Verify missing cache entries are omitted and the host and client plan digests agree.
