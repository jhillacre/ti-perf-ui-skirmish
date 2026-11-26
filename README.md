# ti-perf-ui-skirmish

This [Unity Mod Manager](https://www.nexusmods.com/site/mods/21) mod fixes a
stall in the Terra Invicta skirmish setup menu. Without the mod, the game
freezes each time you add, duplicate, remove, or change a ship. With designs
imported from a save, each freeze can last several seconds. The mod was built
and measured against game version 1.0.65.

## The bug

In the skirmish setup menu, every change to either fleet's ship list freezes
the game. A change is adding, duplicating, removing, or changing a ship. The
freeze grows with the number of ship rows. It also grows with the number of
designs in each row's dropdown. Importing designs from a campaign save
therefore makes the freeze longer, and the more designs that the campaign has,
the longer the freeze.

### Reproduce

These steps use version 1.0.65 without mods. They need no save.

1. In the start menu, open Skirmish.
2. Add ships until each fleet has about 15 rows.
3. Add one more ship. The game freezes for most of a second.

The game also runs the same rebuild once when the main menu loads. `Player.log`
records its time in a `LoadTime: PopulateSkirmishDropdowns` line. On a fresh
launch, the menu starts with the default fleets of 3 ships each and the 45
stock designs. On the test install with no mods, that line read 1,015 ms.

### Cause

The getter `GameControl.scenarioTemplate` returns the field
`_scenarioMetaTemplate`. The game sets that field only when a game starts. In
the start menu, the field is null, so every read calls
`Object.FindObjectOfType<StartMenuController>().GetSelectedScenarioMetaTemplate()`.
`FindObjectOfType` searches every object in the scene. Each read takes about
0.5 ms.

`Loc.T_Scenario` reads `GameControl.scenarioTemplate` on every call.
`TIDataTemplate.displayNameCurrentForStartScreen` calls `Loc.T_Scenario`.

Each change to a fleet runs `StartMenuController.PopulateSkirmishDropdowns`.
That method refills the ship dropdown on every row through
`SkirmishShipListItemController.PopulateShipDropdown`. For each design in the
dropdown, a ship row reads `TISpaceShipTemplate.fullClassName` three times:
once for the label, and twice to compare the design with the row's current
ship. An Add Ship row reads it once. Each read calls
`displayNameCurrentForStartScreen` for the hull name, which searches the scene.

With 23 rows and 115 designs loaded, one click makes about 7,000 scene
searches. The searches took 3.7 s of a 3.8 s frame.

Opening an Add Ship dropdown has the same cause. The tooltip for each design
calls `TISpaceShipTemplate.quickSummary`, which reads `fullClassName`.

### Suggested fix in the game

Make `GameControl.scenarioTemplate` search the scene once instead of on every
read. Either of these changes works:

- Keep a reference to the `StartMenuController`. Set it when the controller
  starts, and clear it when the controller is destroyed. Read the selected
  scenario from that reference.
- Cache the result of the search in `GameControl`.

### Measured

These timings come from one session with 115 designs loaded. Between adds, the
mod's fix was turned off or on in the UMM settings.

| Fleets | Fix | Frame for one add |
|---|---|---|
| 10+13 | off (vanilla) | 3,786 ms |
| 11+13 | off (vanilla) | 3,991 ms |
| 9+14 | on | 54 ms |
| 12+13 | on | 52 ms |

Without the fix, each read of `GameControl.scenarioTemplate` took about
0.52 ms. With the fix, each read took about 0.24 microseconds.

With the fix, the frame for one add is about 70 times shorter. Each add still
refills every row, at about 1.5 ms per row with 115 designs loaded. The time
for one add therefore still grows with the size of the fleets.

The `LoadTime: PopulateSkirmishDropdowns` line from a fresh launch gives a
second comparison, with the default fleets and stock designs:

| Launch | `PopulateSkirmishDropdowns` |
|---|---|
| No mods | 1,015 ms |
| Other mods loaded, no fix | 994 ms, 1,024 ms |
| With the fix | 423 ms |

### How this was found

The author traced the cause in the game code and wrote this mod with an AI
coding assistant. The author reproduced the freeze in the game without mods.
Every timing in this README comes from the game's `Player.log` or from in-game
runs with the fix turned on and off.

## What the mod does

### Fix

The fix is a Harmony prefix on the `GameControl.scenarioTemplate` getter, in
`StartMenuLookup.cs`. While `_scenarioMetaTemplate` is null, the prefix keeps
the `StartMenuController` that the first search found. The prefix returns the
scenario from that controller while the controller's GameObject is active. The
search would find the same controller, so the getter returns the same
template.

The prefix runs the vanilla getter in these cases:

- A game has started, so `_scenarioMetaTemplate` is set.
- The search finds no controller.
- The prefix throws an exception. The mod then logs the error and stops using
  the cache for the rest of the session.

The UMM setting "Fix: cache the start menu lookup" turns the fix on and off.
The setting is on by default and takes effect without a restart.

### Timing

The mod writes timings to the UMM log, so that you can repeat the measurements
above. The log is `<install>\TerraInvicta_Data\Managed\UnityModManager\Log.txt`.
The UMM window (`Ctrl+F10`) also shows it. The UMM setting "Log menu timings"
turns the timings on and off. The setting is on by default.

The mod logs a frame when the frame takes at least as long as the threshold.
The default threshold is 50 ms. The mod logs these frames:

- A frame that contains a timed method. The line gives each method's call count
  and total time. The next line gives the time of the following frame, because
  Unity can rebuild the menu's layout in that frame.
- A frame in which the skirmish setup menu is open, even when the frame contains
  no timed method.

Each line ends with the fleet sizes, the number of designs loaded, and whether
the fix is on. This example shows the format; the numbers are not a
measurement:

```
frame 812.0 ms | Row.OnShipDropdownChanged 1x 790.0 ms | Menu.PopulateSkirmishDropdowns 1x 780.0 ms | Row.PopulateShipDropdown 68x 600.0 ms | ... | callees: Template.displayNameCurrentForStartScreen 7176x 722.8 ms | ... | skirmish fleets 40+26, designs 46, lookup cache off
```

A method's time includes the methods that it calls. For example, the time for
`Menu.PopulateSkirmishDropdowns` includes its `Row.PopulateShipDropdown` calls.
The mod counts a recursive or re-entrant call, but times only the outermost
call.

The mod times these menu methods:

- `SkirmishShipListItemController`: `OnShipDropdownChanged`, `AddSpecificShip`,
  `AddShipSelected`, `DuplicateShip`, `OnTrashSelected`,
  `PopulateShipDropdown`, `SetShipDamageImages`, `SetTooltipDelegate`, and
  `SetAddShipButtonDropdownTooltipDelegates`.
- `StartMenuController`: `InitializeSkirmishMenu`,
  `PopulateSkirmishDropdowns`, `SetFleetScores`, and `OnShipDropdownChanged`.
- `TMPro.TMP_Dropdown.Show`.

The methods after `callees:` are general-purpose methods. The mod counts them
only while a menu method is running. The mod times these callees:

- `GameControl.scenarioTemplate`.
- `TIDataTemplate.displayNameCurrentForStartScreen`.
- `TISpaceShipTemplate`: `fullClassName`, `quickSummary`,
  `TemplateSpaceCombatValue`, and `UnnormalizedTemplateSpaceCombatValue`.
- `Loc.T`, both overloads.
- `TMPro.TMP_Dropdown`: `ClearOptions`, `RefreshShownValue`, the `value`
  setter, and `SetValueWithoutNotify`.

## Install

You need Unity Mod Manager. Build the mod, then copy or link
`dist\TIPerfUISkirmish` into `<install>\Mods\Enabled\`.

```powershell
dotnet build src/TIPerfUISkirmish
```

## License

0BSD. See [LICENSE](LICENSE).
