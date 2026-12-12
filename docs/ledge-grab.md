# Ledge grab

In the air, face a ledge within reach and press `jump` (Space): the player grabs the edge, pulls up and
climbs over onto the top, ending up standing on it. Unlike a vault (docs/vaulting.md), which starts on the
ground, a ledge grab only starts in the air, and reaches much higher: a standing jump reaches the top of the
4 m `Wall`. Source has no ledge grab; this is a moveme'nt addition, after Mirror's Edge.

## Parameters (`PlayerController`, group Ledge)
| Name | Default | In units |
|---|---|---|
| `MinLedgeHeight` | 0.5 m above the feet | 20 u |
| `LedgeReachAboveHead` | 0.95 m above the head | 37 u |
| `LedgeReach` | 0.4 m | 16 u |
| `MaxLedgeAngle` | 45° | |
| `LedgeCatchTime` | 0.2 s | |
| `LedgeHangDepth` | 0.45 m | 18 u |
| `LedgePullSpeed` | 3.5 m/s | 138 u/s |
| `LedgeMinPullTime` | 0.2 s | |
| `LedgeMantleTime` | 0.3 s | |
| `LedgeViewFollow` | 0.85 | |
| `LedgeLookInTime` / `LedgeLookOutTime` | 0.12 s / 0.3 s | |

## Rules
1. **Starting.** Only in the air (not on a ladder or vaulting), from a jump press, buffered like a jump
   (`JumpBufferTime`), so a press just before the ledge comes into reach still grabs it. Without a ledge in
   reach the press does nothing in the air, as before. On the ground a jump press jumps or vaults as usual.
   A climb that was given up (rule 6) blocks grabbing for 0.3 s.
2. **Ledge in reach.** As for a vault, only the view yaw counts. All of these must hold:
   - the hull swept along the view yaw hits a steep face (`|normal.y| < 0.7`) within `LedgeReach`;
   - the view yaw is within `MaxLedgeAngle` of perpendicular to that face;
   - straight down just behind the face there is a walkable top (`normal.y ≥ 0.7`) between `MinLedgeHeight`
     above the feet and `LedgeReachAboveHead` above the top of the head (the current hull, standing or crouched);
   - the current hull can move against the face (and up to the hang, rule 3), rise until the feet are 5 cm above
     the top, and move across onto it until it is fully past the face;
   - the standing hull fits there, with the top below its centre, so a wall too thin to stand on cannot be
     climbed onto and over.

   With the default jump the head peaks at about 3.22 m (≈ 1.39 m for the feet at 64 Hz), so the highest ledge
   a standing jump reaches is about 4.17 m. On the `Wall` (4 m) the grab is possible from about 0.2 s before the
   peak of the jump until as long after. A crouch jump reaches the same height: the head does not rise any higher.
3. **Catch.** Over `LedgeCatchTime` the body stops, closes the gap to the face, and if it is lower than
   hanging (the edge `LedgeHangDepth` above the eye), is pulled up to there. A grab on a lower ledge keeps the
   body's height. Any flip in progress ends.
4. **Pull-up.** The body rises straight up along the face until the feet are 5 cm above the top, taking
   height / `LedgePullSpeed`, at least `LedgeMinPullTime`, eased in and out. Meanwhile the eye sinks to crouched
   eye height (`CrouchEyeHeight`), like bringing the knees up to mantle, so the hands on the edge stay within
   arm's length.
5. **Mantle.** Over `LedgeMantleTime` the body moves across the edge, eased, until the whole hull is on the top,
   then is set down on it, standing still. The view then rises to standing eye height at the crouch rate
   (`CrouchViewTime`), unless crouch is held.
6. **Blocked.** The climb replaces all other movement (no gravity, air control or crouching). If a move is
   blocked, the climb ends where it is, with no velocity, and the player falls.
7. **Prompt.** At the end of every physics tick the checks of rule 2 run (in the air, not climbing, vaulting or
   on a ladder). While they pass, the HUD shows `Press [Space] to Grab` (the player's `VaultPrompt` label, which
   otherwise shows the vault prompt; also readable as `CanGrabLedge`).
8. **View.** While climbing, the view turns toward the hands on the edge: up at them while hanging, down at
   them once above it (at most 60° up or down), by `LedgeViewFollow` of the way, easing in over `LedgeLookInTime`
   and back to the aim over `LedgeLookOutTime` after the climb. Only the view moves; the aim is unchanged.
9. **Hands.** `LedgeGrabbed(edge, direction)` tells the hands where to hold on, and `LedgeProgress`
   (0 at the grab, 1 caught, 2 pulled up, 3 on the top) drives their animation (docs/hands.md).

## Test course
| Obstacle | Height | Expected |
|---|---|---|
| `Wall` (x = −20, z = −50 … −10) | 4 m | standing jump, then grab near the top of the jump |
| `Block2` | 2 m | grab from the air, e.g. after a running jump that falls short |
| `LadderTower` | 5 m | out of reach |

## Manual tests
- [ ] Stand against the `Wall` and jump: `Press [Space] to Grab` appears near the top of the jump. Press Space: the hands reach up and hook over the edge, the body is pulled up past them, they press down on the top as the body climbs over, then let go; the player stands still on top of the `Wall`.
- [ ] Jump and press Space before the prompt appears (too low): nothing happens. Hold Space through the jump: the grab only happens on a press.
- [ ] Jump at the `Wall` facing it about 30° off: the grab still happens and the player climbs straight across the edge. About 60° off: no prompt.
- [ ] Jump at the `Wall` from 1 m away or further: no prompt until the body is within about 0.4 m of the face.
- [ ] Crouch jump at the `Wall`: the grab works the same; the player stands up on top (stays crouched while crouch is held).
- [ ] Run and jump at `Block2` so that the jump falls short: the prompt appears against its face; Space climbs onto it.
- [ ] Jump at `LadderTower`'s side: no prompt.
- [ ] Look around while climbing: the view keeps turning toward the hands, and returns to where the mouse aims once on top.
- [ ] On the ground in front of `VaultWaist`: Space still vaults (prompt `Press [Space] to Vault`).
