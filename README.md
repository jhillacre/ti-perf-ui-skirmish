# ti-perf-ui-skirmish

A [Unity Mod Manager](https://www.nexusmods.com/site/mods/21) mod for Terra
Invicta that fixes one stall: the skirmish setup menu freezing for seconds each
time a ship is added, duplicated, removed or changed. Built and measured
against game version 1.0.65.

## The bug

In the skirmish setup menu, every change to either fleet's ship list freezes
the game. The freeze grows with the number of ship rows and with the number of
designs in each row's dropdown, so it is worst in large skirmishes that use
designs imported from a save.

**Reproduce (vanilla, 1.0.65):**

1. Start menu > Skirmish.
2. Optional, makes it worse: import ship designs from a campaign save (115
   designs per dropdown in the run below, stock plus imported).
3. Add ships until the two fleets hold about 10 rows each.
4. Add one more ship. The game freezes for about 4 seconds.

The same method also runs once at main menu load; `Player.log` times it as
`LoadTime: PopulateSkirmishDropdowns` (585 to 1,024 ms seen, depending on the
fleets kept from the previous skirmish).

**Cause:** `GameControl.scenarioTemplate` returns `_scenarioMetaTemplate`,
which is set only when a game starts. Until then, which is the whole start
menu, every read falls through to
`Object.FindObjectOfType<StartMenuController>().GetSelectedScenarioMetaTemplate()`:
a search of every object in the scene, about 0.5 ms each. `Loc.T_Scenario`
reads it on every call, and `TIDataTemplate.displayNameCurrentForStartScreen`
calls `Loc.T_Scenario`.

Each change to a fleet runs `StartMenuController.PopulateSkirmishDropdowns`,
which repopulates every row's ship dropdown (`SkirmishShipListItemController.PopulateShipDropdown`).
For each design in each row, `TISpaceShipTemplate.fullClassName` is read twice,
and each read calls `displayNameCurrentForStartScreen` for the hull name. With
23 rows and 115 designs that is about 7,000 scene searches per click, 3.7 s of
a 3.8 s frame. Opening an Add Ship dropdown pays the same cost through
`quickSummary` for the tooltips.

**Suggested fix in the game:** do not search the scene on every read. For
example, keep a reference to the `StartMenuController` (set when it starts,
cleared when it is destroyed) and read the selected scenario from it, or
cache the result of the search in `GameControl`.

**Measured** (one session, 115 designs, the mod's fix toggled between adds):

| Fleets | Fix | Frame for one add |
|---|---|---|
| 10+13 | off (vanilla) | 3,786 ms |
| 11+13 | off (vanilla) | 3,991 ms |
| 9+14 | on | 54 ms |
| 12+13 | on | 52 ms |

Per `GameControl.scenarioTemplate` read: about 0.52 ms vanilla, 0.24 us with
the fix. With the fix, an add still repopulates every row (about 1.5 ms per row
at 115 designs), so the cost still grows with fleet size, but the frame is
about 70 times shorter.

## What the mod does

**Fix** (`StartMenuLookup.cs`, setting "Fix: cache the start menu lookup", on
by default, can be toggled without a restart). A prefix on
`GameControl.scenarioTemplate`: while `_scenarioMetaTemplate` is null, it keeps
the `StartMenuController` found by the first search and reuses it while its
GameObject is active. That is the object the search would return, so the
template returned is unchanged. Once a game starts, or if no controller is
found, or on any error, the vanilla getter runs.

**Timing** (setting "Log menu timings", on by default). Writes to the UMM log
(`<install>\TerraInvicta_Data\Managed\UnityModManager\Log.txt`, or
`Ctrl+F10`), so anyone can repeat the measurement above:

- Every frame that reaches the threshold (default 50 ms) and contains a timed
  method, with each method's call count and inclusive time, followed by the
  next frame's time (the end-of-frame layout rebuild of a click can land
  there).
- Every frame that reaches the threshold while the skirmish setup menu is open,
  even with no timed method in it.

Example line (format only, not a measurement):

```
frame 812.0 ms | Row.OnShipDropdownChanged 1x 790.0 ms | Menu.PopulateSkirmishDropdowns 1x 780.0 ms | Row.PopulateShipDropdown 68x 600.0 ms | ... | callees: Template.displayNameCurrentForStartScreen 7176x 722.8 ms | ... | skirmish fleets 40+26, designs 46, lookup cache off
```

Method times are inclusive: `Menu.PopulateSkirmishDropdowns` contains the
`Row.PopulateShipDropdown` calls it makes. A recursive or re-entrant call is
counted but not timed twice. Methods after `callees:` are general-purpose
methods, counted only while one of the menu methods is running.

Timed menu methods: `SkirmishShipListItemController` (`OnShipDropdownChanged`,
`AddSpecificShip`, `AddShipSelected`, `DuplicateShip`, `OnTrashSelected`,
`PopulateShipDropdown`, `SetShipDamageImages`, `SetTooltipDelegate`,
`SetAddShipButtonDropdownTooltipDelegates`), `StartMenuController`
(`InitializeSkirmishMenu`, `PopulateSkirmishDropdowns`, `SetFleetScores`,
`OnShipDropdownChanged`) and `TMPro.TMP_Dropdown.Show`. Callees:
`GameControl.scenarioTemplate`, `TIDataTemplate.displayNameCurrentForStartScreen`,
`TISpaceShipTemplate` (`fullClassName`, `quickSummary`,
`TemplateSpaceCombatValue`, `UnnormalizedTemplateSpaceCombatValue`), `Loc.T`,
and `TMP_Dropdown` (`ClearOptions`, `RefreshShownValue`, `value` setter,
`SetValueWithoutNotify`).

## Install

Requires Unity Mod Manager. Build, then copy or link
`dist\TIPerfUISkirmish` into `<install>\Mods\Enabled\`.

```powershell
dotnet build src/TIPerfUISkirmish
```

## License

0BSD. See [LICENSE](LICENSE).
