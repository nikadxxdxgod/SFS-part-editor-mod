# SFS Part Editor

**English** · [ქართული](README.ka.md)

A small mod for **Spaceflight Simulator** (Windows / Steam). In the build screen it lets you type exact
values for a placed part: **position, width/height scale and angle**. It uses the game's own Undo/Redo.

- Open or close the panel with the **Part Editor** button in the build screen's top-right row
  (next to Save, Load and Launch), or with **F6**.
- The panel is built from the game's own ModGUI parts (same window, fonts, inputs and buttons).
- It works with the Mod Loader that ships with the game. **UITools is not needed.**
- It is one small DLL (~17 KB). It does not change any game files.

## Install

1. Download `SFSPartEditor.dll` from the [latest release](../../releases/latest).
2. In the game, open **Mod Loader → Open Mods Folder**, then close the game.
3. Copy `SFSPartEditor.dll` into that `Mods` folder. Put it directly in `Mods`, not in `Custom_Assets`.
   The folder is normally here:
   ```text
   <Steam library>\steamapps\common\Spaceflight Simulator\Spaceflight Simulator Game\Mods
   ```
4. Start the game. Find **SFS Part Editor** in Mod Loader and turn it on if it is off.

**Updating:** close the game and replace the old `SFSPartEditor.dll` with the new one.
Mod Loader may have moved the old file into `Mods\SFSPartEditor\`. If so, replace it there.

**From version 1.2.0 or older:** the file used to be called `LocalPartEditor.dll`. Delete it, and the
`Mods\LocalPartEditor\` folder if there is one, so that the mod is not loaded twice.
Do not leave a second copy in `Mods`.

## Use

1. In the build screen, select a placed part with the game's normal selection.
2. Click **Part Editor** at the top right, or press **F6**.
3. Change the values and click **Apply**.

| Field | What it changes |
| --- | --- |
| Position X / Y | The part's absolute position on the build grid |
| Width scale | Width scale: 1 = original, 2 = double, 0.5 = half |
| Height scale | Height scale |
| Angle (degrees) | Rotation in degrees |

- A negative scale mirrors the part on that axis.
- A point or a comma can be used as the decimal separator.
- Allowed values:
  - scale magnitude 0.01 to 100;
  - X/Y position −10000 to 10000;
  - angle −360000 to 360000.
- **Several parts selected:** pick one with **< / >**.
- **Apply** changes only the part shown in the panel. It does not change a symmetric twin.
- **Reload values** reads the part's current values again and throws away typed values you have not applied.
- **Undo / Redo** use the game's shared build history, so they also undo other build actions.
- While the panel is open, the build keyboard shortcuts are paused, so typing in a field cannot change the rocket.
- Mouse clicks on the panel do not reach the build grid.
- Drag the panel by its title. It opens centred and shrinks to fit small screens.
- Typing a number does nothing until you click **Apply**.
- Save the rocket with the game's normal Save.
- If parts overlap, the game's normal *Part Clipping* setting applies.

The panel is in English for compatibility with the game's fonts.

## Compatibility and status

- Built against **Spaceflight Simulator 1.6.00.16** (Steam build 22590699). Other versions are not confirmed.
- Checked so far:
  - the build;
  - 27 unit test assertions for number parsing and limits;
  - a static check that every game method the mod calls exists in the installed game;
  - in-game tests by the author:
    - the F6 panel works (version 1.1.1);
    - the top-right **Part Editor** button appears next to the game's buttons (version 1.2.0).
- The mod changes only a part's position and orientation (scale and angle). Engine thrust, mass and fuel
  are not editable.

If something goes wrong, the game log is normally here:

```text
%USERPROFILE%\AppData\LocalLow\Stef Morojna\Spaceflight Simulator\Player.log
```

Lines from this mod start with `[SFSPartEditor]`. Please [open an issue](../../issues) and attach the
relevant part of the log.

## Build from source

You need Windows and an installed copy of the game. The game's DLLs are used only as compile references;
they are not part of this repository. The C# compiler is the one that comes with the Windows
.NET Framework, so no SDK download is needed.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1          # -> dist\SFSPartEditor.dll
powershell -NoProfile -ExecutionPolicy Bypass -File .\Test.ps1           # unit tests (no game needed)
powershell -NoProfile -ExecutionPolicy Bypass -File .\VerifyGameApi.ps1  # static check against the game
```

The scripts find the Steam copy of the game by themselves. For another location, pass
`-GameDirectory "<...>\Spaceflight Simulator Game"`.

| Path | What it is |
| --- | --- |
| `src/PartEditor.cs` | The mod: Mod Loader entry point, the F6 window, input guard (Harmony), Apply and Undo |
| `src/EditorValues.cs` | Number parsing, formatting and limits (game-independent, unit-tested) |
| `tests/EditorValuesTests.cs` | Unit tests |
| `GamePath.ps1` | Finds the game folder through Steam |
| `dist/` | The released DLL and its SHA-256 hash |

## License

[MIT](LICENSE).

This is an independent fan-made mod. It is not affiliated with or endorsed by the developers of
Spaceflight Simulator. It is not based on the code of other part editor mods.
