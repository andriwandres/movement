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
7. **No re-flip.** A new flip needs the ground and no flip in progress.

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
- [ ] Press F in the air: nothing happens; the flip does not restart.
- [ ] Look up or down before flipping: the view ends at the same pitch after the flip.
- [ ] Flip next to a ladder and grab it: the view snaps level, the hands climb.
