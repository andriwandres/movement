# Crouching

Hold `crouch` (Left Ctrl) to crouch. Behaviour follows Source-engine ducking.

## Parameters
| Name | Default | Source value |
|---|---|---|
| Standing hull height | 1.83 m (from the `Hull` shape) | 72 u |
| `CrouchHullHeight` | 0.91 m | 36 u |
| `EyeHeight` | 1.63 m | 64 u |
| `CrouchEyeHeight` | 0.71 m | 28 u |
| `CrouchSpeedFactor` | 0.333 | `PLAYER_DUCKING_MULTIPLIER` |
| `CrouchViewTime` | 0.15 s | (view smoothing only) |
| `CrawlViewDip` | 20° | (view only) |
| `CrawlDipTime` | 0.25 s | (view only) |

## Rules
1. Crouch is resolved at the start of each physics tick, before jumping and acceleration.
2. **On the ground**, crouching keeps the feet in place and lowers the head.
   Standing up needs room above the head; under a low ceiling the player stays crouched until there is room.
3. **In the air**, crouching keeps the head in place and pulls the feet up by the hull difference (0.92 m).
   This is the crouch jump: jump, then crouch, and the feet clear about 0.9 m more than a normal jump
   (≈ 2.31 m instead of ≈ 1.39 m with the default jump at 64 Hz), so `Block2` (2 m) can only be reached this way.
4. Standing up **in the air** lowers the feet back down. If something is below, the player stays crouched
   and stands up on the ground after landing. The head never rises in the air: otherwise toggling crouch
   in mid-air would climb without limit.
5. Only **ground** wish speed is scaled by `CrouchSpeedFactor`. Air acceleration is unchanged, so strafe
   jumping and bunny hopping work the same while crouched.
6. The hull changes instantly; only the camera eases between eye heights over `CrouchViewTime`.
   When the body is moved by an air crouch, the eye keeps its world height.
7. **Crawling.** Crouched on the ground with no room to stand up (whether or not crouch is held), off ladders
   and not vaulting, the player is crawling (`IsCrawling`, checked after each tick's move). Movement is the same
   as crouched; the hands crawl along the floor (docs/hands.md), and the view pitches down by `CrawlViewDip`,
   easing in and out over `CrawlDipTime`, so they are seen. The aim is not changed. A vault dip at the same
   time does not add to it; the larger one counts.

## Manual tests
- [ ] Crouch on flat ground: view lowers smoothly, top speed drops to ≈ 83 u/s.
- [ ] Walk crouched into the crouch tunnel (x = 20), release crouch inside: player stays crouched, stands up on leaving it.
- [ ] Standing jump onto `Block2` fails; jump then crouch at the peak succeeds.
- [ ] Crouch in mid-air: view height does not jump.
- [ ] Release crouch just before landing: player lands crouched, then stands.
- [ ] Spamming crouch in mid-air does not gain height.
- [ ] Bunny hop while holding crouch: air speed gain is unchanged.
- [ ] Crouch in the open: no view dip. Crouch-walk into the crouch tunnel: the view dips while inside and comes back up on leaving it.
