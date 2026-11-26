# Repository Guidelines

`ti-perf-ui-skirmish` is a Unity Mod Manager (UMM) mod for Terra Invicta, built
with Harmony 2 patches against `Assembly-CSharp.dll`. It fixes one bug: the
skirmish setup menu stalling on every fleet change. See [README.md](README.md),
which opens with the bug report.

Scope is that one bug. A different UI stall gets its own mod and repository, so
the game's developers can review each fix on its own and each mod can be
retired when the game fixes its bug.

Research into how the game works (data formats, decompiling, findings) lives in
the companion notes repository `terra-invicta-recon` (locally at
`E:\code\terra-invicta-recon`). Its `docs/install-layout.md` has the decompile
command.

## Hard rules

- **Never commit game content.** Game assemblies and decompiled code are Pavonis
  Interactive's copyright. Decompile into `/extract/` (gitignored). In code
  comments and docs, quote only identifiers and the short expression needed to
  make a point.
- **References stay in the install.** The project references the game's and
  UMM's assemblies by path with `Private="false"`. Never copy them into the repo
  or the build output.
- **A fix keeps the menu's behavior.** A performance fix must leave the menu's
  contents, selections and side effects (fleet scores, tooltips, sprites) as
  vanilla leaves them. Compare with the fix on and off.
- **Measure, do not assume.** Every fix has its own setting so it can be turned
  on and off in one session, and its effect is stated from timings taken with
  the same menu state both ways.
- **Never break the game.** Every patch body catches its exceptions, logs once,
  and falls back to vanilla behavior. A patch that cannot find its target member
  fails at load.
- **State the version.** Name the game version a change was built and tested
  against.
- ASCII punctuation only. No em or en dashes.

## Conventions

- Each patch file has a header comment stating the vanilla behavior (type and
  method) and what the patch changes.
- `Timing.cs` holds the method and frame timing; `SkirmishTiming.cs` registers
  the skirmish menu's methods with `Timing.Instrument`.
- The README opens with the bug report (symptom, reproduction, cause, suggested
  fix, measurements) in a form that can be posted to the developers as is.
  Keep it current with the code and with measured timings, with fleet sizes and
  game version. Say when an effect has not been measured.
- When the game fixes the bug, retire the mod rather than extend it.

## Verification

```powershell
dotnet build src/TIPerfUISkirmish
```

There is no test suite. A change is verified in game by reading the UMM log
(`Ctrl+F10`). Say what was observed in game and what was only built.
