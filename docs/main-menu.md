# Main menu

The game starts in the main menu: the heading, a **Play** and a **Quit** button over the playground, seen
from a camera that circles the level high above it. Play starts the game where the player spawns; Quit shuts
the game down.

The heading first reads "Move me not". After 1 second the words crash together: "Move" and "not" pull back
and slam into "me", the "t" crushes the "o" against the "n" and the "o" bursts into pieces. "n" and "t" bounce
back, and one piece of the "o" hops over the "n" into the gap as the apostrophe: "Moveme'nt". It plays only
when the game starts; opened again from the game, the menu reads "Moveme'nt" straight away.

During the game, `Escape` returns to the menu. The game is paused where it was left, the camera circles the
current level, and the menu shows **Resume** in place of Play, and Quit as before. `Escape` in that menu
resumes too.

## How it works
`MainMenu` is an autoload scene (`Scenes/MainMenu.tscn`, script `Scripts/UI/MainMenu.cs`) that runs while
the game is paused. Opening the menu:
- pauses the tree, so the player and the level stop;
- makes the menu's own `Camera` current and hides the player's camera node (and with it the hands);
- hides the level's HUD and the key overlay (every visible `CanvasLayer` in the root or the level);
- frees the mouse and focuses Play/Resume, so the menu works with the keyboard too.

Closing it undoes all of that and captures the mouse again. The menu handles `ui_cancel` itself; the player
no longer frees the mouse on `Escape`.

The menu's camera stays in the tree while the game runs. When the level is reloaded (respawn, `R`), the
player's camera is freed and the viewport falls back to it, the only camera left; so the player makes its own
camera current in its `_Ready`. At the start the menu opens after that (deferred) and takes the view over. If
the camera the menu remembered was freed with its level, `Open` looks up the new level's camera.

The orbit is set on the `MainMenu` node: `OrbitCenter` (0, 0, 0), `OrbitRadius` 55 m (inside the
playground's 64 m walls), `OrbitHeight` 32 m (above the 24 m walls and the 18 m crane) and `OrbitPeriod`
120 s per circle. The buttons and their theme are in the scene and can be changed in the editor.

The heading is `MenuTitle` (`Scripts/UI/MenuTitle.cs`), a control that draws the pieces of the words itself
with the font, colours, outline and shadow of its `Style` (`LabelSettings`), so it can move, squash and spin
each piece. `HoldTime` (1 s) is the pause before the crash; the durations of the phases after it are constants
in the script, and distances are fractions of the font size. The "o"'s pieces are arcs of a ring sized from the
font, not cut from the glyph.

## Manual tests
- [ ] Start the game: the menu shows "Move me not", Play and Quit; the camera circles the playground; no
      HUD or key overlay is visible; the mouse is free.
- [ ] After 1 second the words crash together, the "o" bursts and an apostrophe lands: "Moveme'nt".
- [ ] Press Play: the player stands at the fountain, the mouse is captured, the HUD is back.
- [ ] Run somewhere, press `Escape`: the menu shows "Moveme'nt" (no animation), Resume and Quit, the camera
      circles the level.
- [ ] Press Resume (or `Escape`): the player is where they were, with the speed they had.
- [ ] Press `R`: the player respawns at the fountain and the view stays the player's, not the menu's orbit.
- [ ] Respawn (`R`), then press `Escape` and Resume: the menu opens and closes normally, no error in the output.
- [ ] Press Quit, both right at the start and after `Escape` during the game: the game closes.
