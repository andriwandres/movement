# Flips

Pressing **F** (`flip`) on the ground performs a flip. Only the backflip exists so far; front flips and others
are meant to be added as further `PlayerController.FlipKind` values, each with its own launch and hands animation.

## Backflip
1. **Start.** The flip key is buffered like jump (`JumpBufferTime`). On the ground, not on a ladder or vaulting, the backflip
   starts when standing still or moving mostly backwards. Moving forward gives a frontflip, moving mostly sideways
   a side flip (see the table under Side flip).
2. **Wind-up.** Pressing F first starts a wind-up of `BackflipWindupTime`, during which the view ducks by `BackflipDuckDepth`: the hands turn sideways, thumbs up, and swing back behind the back. Movement carries on normally. Leaving the ground, vaulting or grabbing a ladder cancels it.
3. **Launch.** At the end of the wind-up, vertical speed becomes `BackflipUpSpeed`. The speed away from the view direction is raised to at least
   `BackflipBackSpeed`; faster backwards momentum is kept. Normal air movement applies afterwards.
4. **View.** The view pitches one full turn backwards (up, over, and down) over `BackflipDuration`, eased in and out.
   Only the view turns; the aim (`_pitch`) and the mouse are unaffected.
5. **Hands.** `FlipStarted(kind, duration)` (duration = wind-up + flip) makes the hands play `backflip`, stretched to it:
   sideways with thumbs up they swing back behind the back, then thrust up through the view to overhead with spread
   fingers, and come back to the idle pose.
6. **Ladder.** Grabbing a ladder mid-flip ends the flip. Pressing F *on* a ladder backflips off it (see Ladder backflip).
7. **In the air.** A flip can also start in the air, but only while still rising (vertical speed above 0); the momentum rule picks backflip or frontflip as on the ground. It has no wind-up and no push-off: velocity is unchanged and the view turns. The hands start at the launch point of their animation: for a backflip they thrust straight up, for a frontflip they start behind the back and come back round. Falling, nothing happens.
8. **No re-flip.** A new flip needs no flip in progress.

## Parameters (`PlayerController`, group Flip)
| Name | Default | |
|---|---|---|
| `BackflipUpSpeed` | 8.2 m/s | Upward launch speed (a jump is 7.67). |
| `BackflipBackSpeed` | 0 m/s | Least speed away from the view direction after launch. 0: standing still, the flip lands on the same spot; backwards momentum is kept either way. |
| `BackflipMaxForwardSpeed` | 0.5 m/s | Most forward speed at which a backflip can start. |
| `BackflipDuration` | 0.75 s | Time of the view's full turn and of the hands animation. |
| `BackflipWindupTime` | 0.35 s | Delay between the press and the launch. Must match `FLIP_WINDUP` in the generator. |
| `BackflipDuckDepth` | 0.3 m | How far the view sinks during the wind-up (knees bending); it springs back over `BackflipDuckRecoverTime` (0.12 s) at the launch. |

## Manual tests
- [ ] Standing still, press F: the hands turn sideways (thumbs up) and swing behind the back, then the player launches up and back as the hands thrust up in front and the view somersaults.
- [ ] Walk backwards, press F: the flip starts and the backwards speed is kept.
- [ ] Walk forward, press F: nothing happens.
- [ ] Strafe sideways, press F: a side flip, not a backflip (see Side flip).
- [ ] Jump, press F while still rising: the view somersaults backwards and the hands thrust up, without extra height.
- [ ] Jump, press F after the apex while falling: nothing happens.
- [ ] Run, jump, press F while still rising: the view somersaults forwards, the hands come back from behind the back; after the apex, nothing happens.
- [ ] Press F during a flip: the flip does not restart.
- [ ] Look up or down before flipping: the view ends at the same pitch after the flip.
- [ ] Flip next to a ladder and grab it: the view snaps level, the hands climb.

## Frontflip
Same key, chosen by momentum: pressing F with a speed along the view yaw above `BackflipMaxForwardSpeed` flips forward.
- **Wind-up** of `FrontflipWindupTime` (0.2 s, shorter as the player is already moving). The view ducks like for a backflip and movement carries on.
- **Launch.** Vertical speed becomes `FrontflipUpSpeed`; the horizontal momentum is kept, so the player lands further ahead.
- **View.** One full turn forwards (down and over) over `FrontflipDuration`, eased in and out.
- **Hands.** `frontflip`: they swing behind the back during the wind-up, stay there through the launch, and return to the idle pose by the end of the flip. Must match `FRONTFLIP_WINDUP` in the generator.

| Name | Default | |
|---|---|---|
| `FrontflipUpSpeed` | 8.2 m/s | Upward launch speed. |
| `FrontflipDuration` | 0.75 s | Time of the view's full turn. |
| `FrontflipWindupTime` | 0.2 s | Delay between the press and the launch. |

- [ ] Run forward, press F: the hands go behind the back, the player hops and somersaults forwards, keeping their speed; the hands return to the idle pose.

## Side flip
Same key, chosen by momentum. The flip is picked from the horizontal speed along the view yaw (forward) and across it (right):

| Momentum (checked in this order) | Flip |
|---|---|
| sideways > `SideflipMinSideSpeed` and more sideways than forward or backward | side flip that way (right or left) |
| forward > `BackflipMaxForwardSpeed` | frontflip |
| otherwise (backward, or standing still) | backflip |

An exact diagonal (equal sideways and forward or backward speed) is not a side flip.

- **Wind-up** of `SideflipWindupTime` (0.25 s), with the same duck. The hands move apart to the edges of the view.
- **Launch.** Vertical speed becomes `SideflipUpSpeed`; the sideways momentum is kept.
- **View.** One full roll over `SideflipDuration` about the horizontal view direction (not the pitched one), the head going the way of the flip.
- **Hands.** `sideflip_right` / `sideflip_left`: during the wind-up they move apart at an angle, the leading hand (on the side of the flip) diagonally up and out, the other diagonally down and out; at the launch they carry on that way out of frame, and come back to idle as the flip ends. Must match `SIDEFLIP_WINDUP` in the generator.
- **In the air** too, while rising, like the other flips.

| Name | Default | |
|---|---|---|
| `SideflipMinSideSpeed` | 0.5 m/s | Least sideways speed for a side flip. |
| `SideflipUpSpeed` | 8.2 m/s | Upward launch speed. |
| `SideflipDuration` | 0.75 s | Time of the view's full roll. |
| `SideflipWindupTime` | 0.25 s | Delay between the press and the launch. |

- [ ] Strafe right, press F: the right hand moves up and out, the left down and out, the player hops and rolls to the right, the hands leave the view and come back after.
- [ ] Strafe left, press F: the same, rolling left.
- [ ] Run forward, then strafe right and let go of forward; press F while the speed is mostly to the right: side flip to the right.
- [ ] Walk backwards, then strafe right and let go of back; press F while the speed is still mostly backwards: backflip.
- [ ] Strafe right while looking down, press F: the roll stays level with the horizon, not tilted with the view.

## Ladder backflip
Pressing F while on a ladder (`IsOnLadder`) and facing it (view yaw within `MaxLadderBackflipAngle` of the direction into the face) backflips off it, whatever the momentum.
Facing away, F does nothing and the player keeps climbing.
A jump press on the same tick wins and pushes off the ladder as usual.
- **No wind-up.** The player lets go at once: velocity becomes `LadderBackflipAwaySpeed` straight away from the ladder face (horizontally) plus `BackflipUpSpeed` up. Normal air movement applies afterwards.
- **View.** The same backwards somersault as a backflip, over `BackflipDuration`.
- **Hands.** `FlipStarted(Back, 0, BackflipDuration)`: like a flip started in the air, the hands start at the launch of `backflip`, letting go of the rungs and thrusting up.
- **No pull back.** While the flip lasts and the player is in the air, the move keys do not steer back toward the ladder (the part of the wish direction pointing at it is dropped). Otherwise forward, still held from climbing, would brake the push-off within a few ticks (Source air acceleration) and grab the ladder again. Strafing still works.

| Name | Default | |
|---|---|---|
| `LadderBackflipAwaySpeed` | 4 m/s | Horizontal speed away from the ladder face (157 u/s; a ladder jump is 6.86). |
| `MaxLadderBackflipAngle` | 60° | Largest angle between the view yaw and the direction into the ladder face at which F backflips. |

- [ ] Climb `FreeLadder` holding forward, press F: the hands let go and thrust up, the player pushes off up and away and the view somersaults backwards; they land ≈ 3 m from the ladder, not back on it.
- [ ] Hang on a ladder with no keys held, press F: the same.
- [ ] Climb with the view turned away from the ladder (looking down while walking down from the tower top), press F: nothing happens, the player stays on the ladder.
- [ ] On a ladder, look sideways along it (about 90° off), press F: nothing happens. Turn back toward the ladder, press F: the backflip.
- [ ] Press jump and F together on a ladder: a ladder jump, no flip.
- [ ] Backflip off a ladder, strafe during the flip: the player drifts sideways.
