# Key overlay

A translucent overlay in the top-left corner shows the main keys where they are on a
QWERTY keyboard (on a straight grid, without the stagger between the rows), each with its function next to it:

```
        Forward
          [W]               [R] Respawn  (•0-)--Jump / Vault / Climb
Left [A] [S] [D] Right      [F] Flip     (    )
        Back     [C] Set checkpoint
[CTRL] Crouch [    SPACE    ] Jump / Vault / Climb
```

Right of R and F is a mouse. Its wheel is bound to `jump` (scrolling down), and lights up briefly with each
scroll step, the text next to it too. A callout line runs from a dot on the wheel, over the right button, to
the text, so it does not read as the right button's.

| Key   | Action         | Text                 | Text placed  |
|-------|----------------|----------------------|--------------|
| W     | `move_forward` | Forward              | above        |
| A     | `move_left`    | Left                 | left         |
| S     | `move_back`    | Back                 | below        |
| D     | `move_right`   | Right                | right        |
| F     | `flip`         | Flip                 | right        |
| SPACE | `jump`         | Jump / Vault / Climb | right        |
| R     | `respawn`      | Respawn              | right        |
| CTRL  | `crouch`       | Crouch               | right        |
| C     | `checkpoint`   | Set checkpoint       | right        |

While a key's action is held, its cap lights up in the menu's orange and its text turns fully white.

## How it works
`KeyOverlay` (`Scripts/UI/KeyOverlay.cs`) is an autoload `CanvasLayer` (layer 10) that
builds its controls in code: a key cap (`PanelContainer` with a `StyleBoxFlat`) and a label per key, placed by
`Layout()`:
- The keys are on a straight grid: W over S, R over F. A real keyboard staggers its rows (W sits over the gap
  between A and S), which looked unaligned here.
- C is in the Z row, one key right of D, in the gap between the D and F columns, with "Set checkpoint" to its right.
- The space bar is in the row below C and starts under D, as on a keyboard. It ends under F.
- CTRL (1.5 keys wide) is in the space bar's row at the left edge, as on a keyboard, with "Crouch" between it
  and the space bar. When that text does not fit before D, as now, the space bar starts a little later.
- The texts use the keys left out: "Forward" is in the number row above W, "Back" in the Z row below S.
- D and F (and R with F) are pushed apart by the width of "Right", so its text fits between them.

Every frame it checks `Input.IsActionPressed` for each action, so the cap follows the action rather than the
physical key. The keys, actions, texts and their sides are the `Keys` table at the top of the script; sizes
and gaps are the constants under it. `UiScale` (1.5) makes the whole overlay larger: it multiplies the caps,
gaps, font sizes, outlines, borders, corners and the mouse (`MouseIcon.UiScale`), rather than scaling the
drawn overlay, so the text stays sharp.

The mouse is `MouseIcon` (`Scripts/UI/MouseIcon.cs`), a control that draws a body, the split between the two
buttons and the wheel with the caps' styles. It is placed right of the longer of the R and F texts and is as tall
as their two rows; its text is level with the wheel, `MouseIcon.LeaderLength` past the body's right edge, where
the callout line ends. The line lights with the wheel. A wheel step presses and releases `jump` within one frame,
so the wheel cannot light while held like a key: `KeyOverlay._Input` watches for `jump` from a mouse button and
lights the wheel for `WheelFlashTime` (0.15 s), restarted by every step. The event is only watched, not
handled, so the player still jumps from it. Scrolling does not light SPACE.

The main menu hides it like the other HUD layers.

## Manual tests
- [ ] Start the game: the overlay is hidden behind the menu. Press Play: it shows in the top-left corner.
- [ ] The keys sit as on a keyboard, on a grid: W over S, R over F, C between D and F one row lower, the space bar under D to F; no text overlaps
      a key.
- [ ] Hold each of W, A, S, D, F, C, Space and Ctrl: its cap lights up while held and goes dark on release.
- [ ] Press R: the level reloads, and R lights while held.
- [ ] The mouse's text reads "Jump / Vault / Climb", joined to the wheel by a line.
- [ ] Texts, key letters and the mouse's lines are sharp, not blurry.
- [ ] Scroll down one step: the player jumps and the mouse wheel, its line and its text flash; SPACE stays dark. Scroll on: the
      wheel stays lit while scrolling and goes dark shortly after.
- [ ] Scroll up: nothing jumps and the wheel stays dark.
- [ ] Hold several keys at once (W + D + Space): all of them light.
- [ ] Press `Escape`: the menu opens and the overlay is hidden. Resume: the overlay is back.
- [ ] Respawn (`R`): the overlay stays.
