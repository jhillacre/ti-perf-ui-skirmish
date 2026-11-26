# ti-ui-perf

A [Unity Mod Manager](https://www.nexusmods.com/site/mods/21) mod for Terra
Invicta that measures, and will fix, stalls in the game's menus. Built against
game version 1.0.65.

Status: one fix, measured in game.

## Intent

Some menus freeze the game for a noticeable time on a single click. Each fix in
this mod should be small enough to read as a proposed change to the game's own
code, and should come with before and after timings taken in one session.

## Changes

**Start menu lookup cache** (`StartMenuLookup.cs`, setting "Fix: cache the
start menu lookup", on by default). Until a game starts,
`GameControl.scenarioTemplate` searches the whole scene with
`Object.FindObjectOfType<StartMenuController>()` on every read. Every
scenario-aware name lookup (`Loc.T_Scenario`, through
`displayNameCurrentForStartScreen`) reads it, and the skirmish menu makes
thousands of those per click: each ship row lists every design by its full
class name. The mod keeps the controller found by the first search and reuses
it while it is active, so the result is the same object vanilla finds.

## Measurement

With "Log menu timings" on (the default), the mod writes to the UMM log
(`<install>\TerraInvicta_Data\Managed\UnityModManager\Log.txt`, or `Ctrl+F10`):

- Every frame that reaches the threshold (default 50 ms) and contains a timed
  method, with each method's call count and inclusive time, followed by the
  next frame's time (the end-of-frame layout rebuild of a click can land
  there).
- Every frame that reaches the threshold while the skirmish setup menu is open,
  even with no timed method in it.

Example line (format only, not a measurement):

```
frame 812.0 ms | Row.OnShipDropdownChanged 1x 790.0 ms | Menu.PopulateSkirmishDropdowns 1x 780.0 ms | Row.PopulateShipDropdown 68x 600.0 ms | ... | skirmish fleets 40+26, designs 46
```

Method times are inclusive: `Menu.PopulateSkirmishDropdowns` contains the
`Row.PopulateShipDropdown` calls it makes. A recursive or re-entrant call is
counted but not timed twice.

Timed in the skirmish setup menu: `SkirmishShipListItemController`
(`OnShipDropdownChanged`, `AddSpecificShip`, `AddShipSelected`,
`DuplicateShip`, `OnTrashSelected`, `PopulateShipDropdown`,
`SetShipDamageImages`, `SetTooltipDelegate`,
`SetAddShipButtonDropdownTooltipDelegates`), `StartMenuController`
(`InitializeSkirmishMenu`, `PopulateSkirmishDropdowns`, `SetFleetScores`,
`OnShipDropdownChanged`) and `TMPro.TMP_Dropdown.Show`.

## Effect

Game 1.0.65, skirmish setup menu, 115 designs in each ship list (stock plus
designs imported from a save), one session, cache toggled in the UMM menu
between adds:

| Fleets | Lookup cache | Frame for one add |
|---|---|---|
| 10+13 | off | 3,786 ms |
| 11+13 | off | 3,991 ms |
| 9+14 | on | 54 ms |
| 12+13 | on | 52 ms |

Per `GameControl.scenarioTemplate` read: about 0.52 ms off, 0.24 us on. With
the cache on, an add still rebuilds every row (about 1.5 ms per row at 115
designs), so the cost still grows with fleet size, but the frame is about 70
times shorter.

## Install

Requires Unity Mod Manager. Build, then copy or link `dist\TIUIPerf` into
`<install>\Mods\Enabled\`.

```powershell
dotnet build src/TIUIPerf
```

## License

0BSD. See [LICENSE](LICENSE).
