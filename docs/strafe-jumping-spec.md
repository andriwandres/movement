# Strafe Jumping — Generic Movement Spec

## 1. Principle
Air acceleration limits only the velocity component **along the wish direction**, not total speed. If input direction stays roughly perpendicular to current velocity, each tick adds speed without hitting the limit, so total speed can grow without a hard bound (`|v'| = √(|v|² + a²)` for a perpendicular addition `a`).

Three conditions are required:
1. Airborne movement uses a **projected-speed** acceleration rule (below).
2. The player can **steer the wish direction independently of velocity** (view rotation while holding a sideways key).
3. Air has **little or no friction**.

## 2. Parameters (all tunable)
| Name | Role | Typical range |
|---|---|---|
| `GroundAccel` | Ground acceleration rate | 5–10 |
| `AirAccel` | Air acceleration rate | 10–100 (higher = more control) |
| `GroundFriction` | Deceleration on ground | 4–8 |
| `MaxGroundSpeed` | Wish-speed cap on ground | game-defined |
| `AirWishCap` | Cap on wish speed **in air only** | ~0.1–0.15 × MaxGroundSpeed |
| `Gravity`, `JumpSpeed` | Vertical motion | game-defined |
| `TickRate` | Fixed simulation rate | 60–128 Hz |

`AirWishCap` is the key knob: it sets how much speed can be gained per tick. Raising it makes strafing stronger. Raising `AirAccel` lets you reach that cap sooner, per tick.

## 3. Core acceleration function
Used for both ground and air, with different parameters:

```
function Accelerate(vel, wishDir, wishSpeed, accel, dt, wishSpeedUncapped):
    current  = dot(vel, wishDir)          // projection on wish direction
    addSpeed = wishSpeed - current
    if addSpeed <= 0: return vel
    gain = min(accel * dt * wishSpeedUncapped, addSpeed)
    return vel + gain * wishDir
```
- Ground: `wishSpeed = wishSpeedUncapped = min(input magnitude * MaxGroundSpeed, MaxGroundSpeed)`.
- Air: `wishSpeedUncapped` as above; `wishSpeed = min(wishSpeedUncapped, AirWishCap)` for the projection test. The gain scale keeps the uncapped value.

## 4. Per-tick order
1. Read input → `wishDir` (from view yaw and move axes, horizontal plane only).
2. If grounded **at tick start**: apply friction, then ground `Accelerate`.
3. Else: air `Accelerate` (no friction).
4. Apply gravity; handle jump (set vertical velocity to `JumpSpeed`).
5. Move and collide; update grounded state.

Horizontal speed must **not** be clamped while airborne.

## 5. Why it works
With `v ⟂ wishDir`, `current ≈ 0`, so `addSpeed ≈ AirWishCap`, and the full cap is added each tick. The optimal angle between velocity and wishDir is
`θ = acos((AirWishCap − gain) / |v|)`, approaching 90° as speed rises. A wish direction aligned with velocity (`current ≥ AirWishCap`) adds nothing. One rotated past velocity decelerates.

## 6. Player technique (what the system must permit)
- Hold one sideways key and turn the camera the same way, producing an arc.
- Alternate sides to zig-zag.
- Forward + sideways together keeps wishDir nearer velocity and gains less.

## 7. Chaining jumps (bunny hopping)
- Friction applies only if grounded at tick start. A jump on the landing tick incurs zero friction.
- Provide a **jump buffer** (jump input held or pressed within N ms) and an optional `AutoHop` flag for easier chaining.
- Optional limiter: on landing, clamp horizontal speed to `k * MaxGroundSpeed` to cap runaway speed.

## 8. Implementation requirements
- Fixed timestep for movement; never frame-dependent.
- Wish direction derived from camera yaw, independent of velocity.
- Acceleration scaled by `dt` for tick-rate consistency.
- Clamp the projected component, never `|velocity|` (unless a deliberate landing limiter).
- Keep ground and air parameter sets separate.

## 9. Tuning
- **Speed gain per tick** ≈ `AirWishCap` at 90°. Verify by logging speed over a held strafe arc.
- **Too weak:** raise `AirWishCap` or `AirAccel`. **Too strong:** add a landing limiter or lower the cap.

## 10. Common pitfalls
- Clamping total speed in air.
- Applying friction on the jump tick.
- Using camera-relative velocity instead of world-space projection.
- Frame-rate-dependent `dt`.
- Using the capped `wishSpeed` for the gain scale, which weakens air control.

---

# Test Cases

Reference parameters used unless stated otherwise:
`MaxGroundSpeed = 250`, `AirWishCap = 30`, `AirAccel = 12`, `GroundFriction = 5`, `TickRate = 64` (`dt = 1/64`). Positions are horizontal-plane vectors; speeds in units/s. "Tolerance" = ±0.5 unless stated.

## A. Unit tests: `Accelerate`

| ID | Setup | Expected |
|---|---|---|
| A1 | `vel=(0,0)`, `wishDir=(1,0)`, ground, full input | Gain = `min(GroundAccel·dt·250, 250)`; result along +X, never exceeds 250 after repeated ticks. |
| A2 | `vel=(300,0)`, `wishDir=(1,0)`, ground | No change (`addSpeed ≤ 0`). |
| A3 | Air, `vel=(0,0)`, `wishDir=(1,0)` | `addSpeed = 30`; gain = `min(12·dt·250, 30)` = `min(46.9, 30)` = **30**; result speed 30. |
| A4 | Air, `vel=(400,0)`, `wishDir=(0,1)` (perpendicular) | `current=0`, gain = 30; new speed = `√(400²+30²)` ≈ **401.12**. |
| A5 | Air, `vel=(400,0)`, `wishDir=(1,0)` (aligned) | `current=400 ≥ 30`; velocity unchanged. |
| A6 | Air, `vel=(400,0)`, `wishDir=(-1,0)` (opposed) | `current=-400`; `addSpeed=430`; gain = `min(46.9, 430)` = 46.9; speed drops to ≈ 353.1. |
| A7 | Air, `vel=(0,20)`, `wishDir=(0,1)` | `addSpeed = 10`; gain = 10; speed ends exactly at 30. |
| A8 | Air, gain scale uses capped speed (bug variant) | Must **fail** the check in A3 (`12·dt·30 = 5.6 ≠ 30`). Confirms uncapped scale is used. |

## B. Unit tests: friction and ground state

| ID | Setup | Expected |
|---|---|---|
| B1 | Grounded at tick start, no input, `vel=(250,0)` | Speed decreases per friction rule; reaches 0 in finite time, never reverses sign. |
| B2 | Airborne, no input, `vel=(250,0)` | Horizontal velocity unchanged tick to tick. |
| B3 | Land on tick N, jump pressed tick N | Zero friction applied; horizontal speed identical before and after landing. |
| B4 | Land on tick N, jump pressed tick N+1 | Exactly one friction application; speed reduced by one-tick friction amount. |

## C. Simulation tests (headless, scripted input)

| ID | Scenario | Expected |
|---|---|---|
| C1 | Airborne, `vel=(250,0)`, hold forward only, camera fixed, 64 ticks | Horizontal speed stays 250 (±tolerance). No gain. |
| C2 | Airborne, `vel=(250,0)`, hold `D`, camera yaw rotates each tick so `wishDir` stays at the optimal angle to velocity, 64 ticks | Speed strictly increases every tick. Per-tick gain ≈ `30² / (2·|v|)` (≈ 1.8 at 250). With exactly perpendicular wishDir, `|v|² = 250² + 64·30²`, so final speed ≈ **346.6**. |
| C3 | Same as C2 but camera does not rotate | Gain stops once `current ≥ 30`; speed growth plateaus near start. |
| C4 | Same as C2 but camera over-rotates so `wishDir` passes velocity | Speed decreases over the over-rotated ticks. |
| C5 | Hold `W`+`D` with equivalent camera tracking | Final speed strictly less than C2's. |
| C6 | Alternate `A`/`D` with matching camera sweeps (zig-zag), 3 s | Speed increases overall; no tick shows horizontal clamp at `MaxGroundSpeed`. |
| C7 | Perfect bunny-hop chain: 10 hops, jump on landing tick each time, strafe-turning in air | Speed monotonically rises across hops; no friction events logged. |
| C8 | Same chain with 1 ground tick between hops | Speed lower than C7 by the accumulated friction loss; each landing shows a friction event. |
| C9 | Landing limiter enabled (`k = 1.1`) | After each landing, horizontal speed ≤ `1.1 · 250 = 275`. Disabled → no clamp. |
| C10 | `AutoHop` on, jump held through landing | Hop occurs on landing tick without re-pressing. Off → no hop. |
| C11 | Jump buffer window = 100 ms, press 80 ms before landing | Jump triggers on landing tick. Press 120 ms before → no jump. |

## D. Property and invariant tests

| ID | Invariant |
|---|---|
| D1 | **Tick-rate independence.** Run C2 at 60, 64, 128 Hz with the same real-time camera rotation rate. Final speeds agree within 2 %. |
| D2 | **Projection rule.** For any random `vel`, `wishDir`, after one air tick `dot(vel', wishDir) ≤ max(dot(vel, wishDir), AirWishCap)` (+ε). |
| D3 | **No clamp in air.** For 10,000 random air ticks, horizontal speed never decreases except when `dot(vel, wishDir) < 0`. |
| D4 | **Gain bound.** Per tick, `|vel'| − |vel| ≤ AirWishCap` (+ε). |
| D5 | **Determinism.** Same input log yields the identical velocity trace (bit-exact on the same platform). |
| D6 | **Frame independence.** Varying render frame rate (30–240 fps) with fixed tick rate gives the identical velocity trace. |
| D7 | **Vertical isolation.** Horizontal acceleration is unaffected by vertical velocity or gravity. |

## E. Optimal-angle verification

For `|v| = 400`, `AirWishCap = 30`, `gain = 30`:
- `θ = acos((30 − 30)/400) = 90°`: per-tick speed gain ≈ 1.12 (`√(400²+30²) − 400`).
- With the gain unclamped by `AirAccel`, `|v'|² = |v|² + 30² − c²` where `c = |v|·cosθ` is the projection onto `wishDir`; this is maximal at `c = 0` (θ = 90°).
- Gain is zero whenever `c ≥ 30`, i.e. θ ≤ `acos(30/400)` ≈ 85.7°. At 85°, no speed is gained.
- Sweep θ from 0° to 180° in 1° steps (same start velocity each time, one tick). Assert: gain = 0 for θ ≤ 85°; the argmax lies within ±5° of 90°; for θ > 90° the gain declines again.
- At low speeds (e.g. `|v| = 60`), `AirAccel·dt·wishSpeed` (46.9) does not clamp, and the optimum is still 90° for this model; re-run the sweep to confirm.

## F. Acceptance checklist
- [ ] A1–A8 pass
- [ ] B1–B4 pass
- [ ] C1–C11 pass with stated tolerances
- [ ] D1–D7 pass
- [ ] E angle sweep within ±5° of analytic optimum
- [ ] Manual playtest: arc strafes feel controllable, speed readout rises, over-turning visibly slows the player
