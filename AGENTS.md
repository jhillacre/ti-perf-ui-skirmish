# Repository Guidelines

`ti-ui-perf` is a Unity Mod Manager (UMM) mod for Terra Invicta, built with
Harmony 2 patches against `Assembly-CSharp.dll`. It measures and fixes stalls in
the game's menus. See [README.md](README.md) for usage.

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

- One file per menu, each with a header comment stating the vanilla behavior
  (type and method) and what the patch changes.
- `Timing.cs` holds the shared method and frame timing; a menu file registers
  its methods with `Timing.Instrument`.
- Keep the README's Changes and Effect sections current: what vanilla does, what
  the mod changes, and measured timings with fleet sizes and game version. Say
  when an effect has not been measured.

## Verification

```powershell
dotnet build src/TIUIPerf
```

There is no test suite. A change is verified in game by reading the UMM log
(`Ctrl+F10`). Say what was observed in game and what was only built.
