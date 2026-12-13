# Checkpoints

Pressing `C` (action `checkpoint`) makes where the player stands the respawn point. After that, `R`
(`respawn`) reloads the level as before, but the player starts at the checkpoint, looking where it looked when
it was set, standing and still. Pressing `C` again moves the checkpoint; there is one at a time.

A red triangular flag on a pole marks the checkpoint. It is hidden while the player stands on it (right after
setting it, or after a respawn), so it does not fill the view, and shows once the player steps away.

A checkpoint is only set while standing on the floor where the standing hull fits, and not while vaulting,
climbing a ledge or on a ladder. Pressed in the air, crouched under something low or mid-move, `C` does
nothing, so a respawn never starts in a fall, in a ceiling or halfway through a move.

## How it works
- `LevelSelect` (`Scripts/World/LevelSelect.cs`), the autoload that reloads the level, keeps the checkpoint
  (`LevelSelect.Checkpoint`: the level's scene path, position, view yaw and pitch) in a static field, since the
  player is freed with the level on every respawn.
- `PlayerController._UnhandledInput` sets it on `checkpoint`. In `_Ready`, the player moves to the checkpoint
  of the level it is in, if there is one, and resets physics interpolation so it appears there rather than
  gliding over from the level's spawn.
- The flag is `CheckpointFlag` (`Scripts/World/CheckpointFlag.cs`), built in code: a cylinder for the pole
  (1.4 m) and a double-sided, slightly self-lit red triangle at its top. It has no collision. The player adds
  it to the level when it sets a checkpoint or spawns at one (deferred, since in `_Ready` the level is still
  busy), and moves it on the next `C`. It is top level, so its position is the checkpoint's world position,
  and not physics-interpolated, so it jumps to a new spot. Each frame it hides while the player is within
  0.6 m of the pole, horizontally.
- A checkpoint belongs to the level it was set in (the scene the player is part of), so it is ignored in
  another level. It lasts until the game is closed.

## Manual tests
- [ ] Without a checkpoint, `R` respawns at the level's spawn.
- [ ] Walk somewhere, look in some direction and press `C`; walk away and press `R`: the player starts at
      that spot, looking the same way, standing still.
- [ ] Press `C` somewhere else, then `R`: the player starts at the new spot.
- [ ] Press `C` in the air, on a ladder or crouched in a crawl space, then `R`: the old checkpoint (or the
      level's spawn) is used.
- [ ] Press `C` and step away: a red flag stands where the player was. Press `C` elsewhere: the flag moves
      there; there is only one.
- [ ] After `R` at a checkpoint the flag is not in view; step away and it is behind/under the start spot.
- [ ] Without a checkpoint there is no flag; failed presses of `C` do not move it.
- [ ] `C` lights in the key overlay while held.
- [ ] With the main menu open, `C` does nothing.
