# Flips

Pressing **F** (`flip`) on the ground performs a flip. Only the backflip exists so far; front flips and others
are meant to be added as further `PlayerController.FlipKind` values, each with its own launch and hands animation.

## Backflip
1. **Start.** The flip key is buffered like jump (`JumpBufferTime`). On the ground, not on a ladder or vaulting, the backflip
   starts if the horizontal speed along the view yaw is at most `BackflipMaxForwardSpeed`: standing still, moving
   sideways, or moving backwards. Moving forward faster than that does nothing.
2. **Wind-up.** Pressing F first starts a wind-up of `BackflipWindupTime`, during which the view ducks by `BackflipDuckDepth`: the hands turn sideways, thumbs up, and swing back behind the back. Movement carries on normally. Leaving the ground, vaulting or grabbing a ladder cancels it.
3. **Launch.** At the end of the wind-up, vertical speed becomes `BackflipUpSpeed`. The speed away from the view direction is raised to at least
   `BackflipBackSpeed`; faster backwards momentum is kept. Normal air movement applies afterwards.
4. **View.** The view pitches one full turn backwards (up, over, and down) over `BackflipDuration`, eased in and out.
   Only the view turns; the aim (`_pitch`) and the mouse are unaffected.
5. **Hands.** `FlipStarted(kind, duration)` (duration = wind-up + flip) makes the hands play `backflip`, stretched to it:
   sideways with thumbs up they swing back behind the back, then thrust up through the view to overhead with spread
   fingers, and come back to the idle pose.
6. **Ladder.** Grabbing a ladder mid-flip ends the flip.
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
- [ ] Strafe sideways, press F: the flip starts.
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
