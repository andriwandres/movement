# Main menu

The game starts in the main menu: the heading "Moveme'nt" and a **Play** button over the playground, seen
from a camera that circles the level high above it. Play starts the game where the player spawns.

During the game, `Escape` returns to the menu. The game is paused where it was left, the camera circles the
current level, and the menu shows **Resume** in place of Play, and a **Quit** button that shuts the game down.
`Escape` in that menu resumes too.

## How it works
`MainMenu` is an autoload scene (`Scenes/MainMenu.tscn`, script `Scripts/UI/MainMenu.cs`) that runs while
the game is paused. Opening the menu:
- pauses the tree, so the player and the level stop;
- makes the menu's own `Camera` current and hides the player's camera node (and with it the hands);
- hides the level's HUD and the `LevelSelect` keys (every visible `CanvasLayer` in the root or the level);
- frees the mouse and focuses Play/Resume, so the menu works with the keyboard too.

Closing it undoes all of that and captures the mouse again. The menu handles `ui_cancel` itself; the player
no longer frees the mouse on `Escape`.

The orbit is set on the `MainMenu` node: `OrbitCenter` (0, 0, 0), `OrbitRadius` 55 m (inside the
playground's 64 m walls), `OrbitHeight` 32 m (above the 24 m walls and the 18 m crane) and `OrbitPeriod`
120 s per circle. The heading, buttons and their theme are in the scene and can be changed in the editor.

## Manual tests
- [ ] Start the game: the menu shows "Moveme'nt" and Play, no Quit; the camera circles the playground; no
      HUD or level keys are visible; the mouse is free.
- [ ] Press Play: the player stands at the fountain, the mouse is captured, the HUD is back.
- [ ] Run somewhere, press `Escape`: the menu shows Resume and Quit, the camera circles the level.
- [ ] Press Resume (or `Escape`): the player is where they were, with the speed they had.
- [ ] Load the test course (`1`), press `Escape`: the menu circles the test course.
- [ ] Press Quit: the game closes.
