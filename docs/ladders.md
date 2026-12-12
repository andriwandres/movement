# Ladders

Ladders follow Source-engine ladder movement (`CGameMovement::LadderMove`).
A ladder is a `Ladder` node (`Scripts/World/Ladder.cs`): a solid box with rails and rungs,
origin at the bottom centre, sized with `Height`, `Width`, `Depth` and `RungSpacing`.
Any side face of the box can be climbed.

## Parameters
| Name | Default | Source value |
|---|---|---|
| `ClimbSpeed` | 2.54 m/s | 200 u/s (`MAX_CLIMB_SPEED`); here 100 u/s, so the hands (docs/hands.md) climb at a believable pace |
| `LadderJumpSpeed` | 6.86 m/s | 270 u/s |
| `LadderReach` | 0.0508 m | 2 u (`LadderDistance()`) |
| `LedgeLadderDrop` | 0.25 m | 10 u (not in Source) |
| `LadderForwardDrift` | 0 | 1 (no damping) |
| `LadderStrafeFactor` | 0.5 | 1 (no damping) |

## Rules
1. **Grabbing.** Each tick the hull is test-moved `LadderReach` in the wish direction.
   If it hits a `Ladder` face, the player is on the ladder. Standing next to a ladder without
   moving into it does nothing. Faces with `|normal.y| ≥ 0.7` (the ladder's top) never count.
   **Walking off a ledge onto a ladder** (not in Source): on the tick the player walks (not jumps)
   off a ledge, the hull is lowered by `LedgeLadderDrop` and probed back against this tick's walk.
   A ladder face behind it that faces the walking direction is grabbed: the player drops onto it and
   hangs, and holding forward then walks down the ladder (forward points away from the face, see rule 3).
   For this to work, the ladder's top must reach to within `LedgeLadderDrop` of the ledge.
2. **Staying on.** While climbing, the probe goes straight at the ladder face (`-normal`) instead,
   so the player stays on with no keys held, hanging in place.
3. **Climbing.** Ladder movement replaces ground and air movement: no gravity, no friction.
   Velocity is built from the view direction *including pitch* and the move keys
   (each ±`ClimbSpeed`, not normalised):
   - the part pointing into the face becomes movement up the ladder, the part pointing away moves down;
   - the sideways part (horizontal, along the face) is damped, unlike Source: the forward/back keys
     keep `LadderForwardDrift` of theirs (0: none), the strafe keys keep `LadderStrafeFactor` (half).

   So forward while looking level climbs at 100 u/s; looking up climbs faster (up to ≈ 141 u/s at 45°);
   looking far down while pressing forward descends. Backward climbs down.
   With the view turned off the ladder, forward still climbs straight up, only slower (× cos of the angle).
   In Source the sideways part is kept in full, so at 25° off-axis the player drifts off the side
   about ¾ s into the climb.
4. **Leaving.**
   - *Jump:* velocity becomes `LadderJumpSpeed` straight away from the face.
   - *Flip (F):* when facing the ladder, a backflip off it, pushing away from the face and up (docs/flips.md, Ladder backflip).
   - *Top:* once the hull rises past the ladder, normal movement resumes with the climb speed
     still upward; holding forward carries the player onto the ledge behind the ladder.
   - *Sides:* strafing (at 50 u/s by default) past the ladder's edge drops the player off,
     keeping the sideways speed.
   - *Bottom:* on the floor, moving away from the face adds `ClimbSpeed` away from the ladder.
5. A jump press is taken from the same jump buffer as ground jumps. Source uses the held button,
   so holding jump while touching a ladder pushes off every tick there; here only presses do
   (or holding jump with `AutoHop`).
6. **Hands.** While climbing, the first-person hands grip the rungs hand over hand, in step with the climb (docs/hands.md).

## Manual tests
- [ ] Walk into `TowerLadder` (x = −10, z = 7): the player climbs at ≈ 100 u/s and steps onto the tower top.
- [ ] Look up while climbing: faster. Look down and press forward: the player climbs down.
- [ ] Let go of all keys on `FreeLadder` (x = −4): the player hangs in place.
- [ ] Jump on the ladder: the player is pushed straight off it.
- [ ] Strafe on the ladder: the player slides sideways at ≈ 50 u/s and drops off the edge.
- [ ] Climb with the view turned ≈ 25° away from the ladder: the player climbs straight up and does not drift off.
- [ ] Climb down to the floor, then press back: the player leaves the ladder.
- [ ] Stand on top of `FreeLadder`: the player does not grab it.
- [ ] Walk forward off the tower top over its ladder: the player grabs it, walks down at ≈ 100 u/s and walks away at the bottom.
- [ ] Same, but let go of forward halfway down: the player hangs.
- [ ] Walk off the tower top beside the ladder: the player falls normally.
