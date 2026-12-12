# Vaulting

Face the edge of a low obstacle and press `jump` (Space) while on the ground:
instead of jumping, the player plants their hands and pushes off over it, like a parkour vault,
gaining height and forward speed. A deeper obstacle (a platform) is vaulted onto instead.
Source has no vault; this is a moveme'nt addition.

## Parameters
| Name | Default | In units |
|---|---|---|
| `MinVaultHeight` | 0.2 m | 8 u |
| `MaxVaultHeight` | 2.0 m | 79 u |
| `HighVaultHeight` | 1.2 m | 48 u |
| `HighVaultSpeedFactor` | 0.85 | |
| `MaxVaultDepth` | 1.0 m | 40 u |
| `VaultReach` | 1.5 m | 59 u |
| `MaxVaultAngle` | 30° | |
| `VaultRiseSpeed` | 5 m/s | 197 u/s |
| `VaultUpSpeed` | 3 m/s | 118 u/s |
| `VaultSpeedBoost` | 1.27 m/s | 50 u/s |
| `VaultMinSpeed` | 6.35 m/s | 250 u/s |
| `VaultClearance` | 0.05 m | 2 u |
| `VaultViewDip` | 18° | |
| `VaultDipInTime` / `VaultDipOutTime` | 0.08 s / 0.3 s | |

## Rules
1. **Starting.** Only on the ground, from a jump press (the same jump buffer as normal jumps,
   so a press just before landing vaults on the landing tick). If no vault is possible, the press is a normal jump.
   Ladders take precedence.
2. **Compatible obstacle.** Only the view yaw counts: the player need not look at the obstacle,
   only face it. All of these must hold:
   - the hull, lifted 5 cm off the floor and swept along the view yaw, hits a steep face (`|normal.y| < 0.7`);
   - the view yaw is within `MaxVaultAngle` of perpendicular to that face;
   - straight down just behind the face there is a walkable top (`normal.y ≥ 0.7`) between `MinVaultHeight`
     and `MaxVaultHeight` above the feet;
   - just below that top, the near face is within `VaultReach` of the hull;
   - the current hull (standing or crouched) can move diagonally up onto the edge (rule 4), and from
     there move across until it is past the far face (vault over) or fully onto the top (vault onto).

   **Over or onto.** A ray cast back toward the near face from `MaxVaultDepth` beyond it looks for the far face.
   If it finds one, the obstacle is thin and the player vaults *over* it. If not (the ray starts inside a
   thicker obstacle), it is a platform and the player vaults *onto* it.
3. **Direction.** The vault always goes straight across the edge (along the near face's normal),
   not along the view, so vaulting at an angle still crosses the obstacle the short way.
4. **Plant.** The vault replaces all other movement: no gravity, friction or air control. The player
   moves in a straight diagonal line onto the edge: the feet end `VaultClearance` above the top just as
   the hull reaches the near face. Rising takes at least height / `VaultRiseSpeed`, crossing the gap at
   least gap / forward speed (but never slower than run speed, `MaxGroundSpeed`); the longer of the two sets
   the plant's duration, about 0.2–0.25 s with the defaults at any gap up to waist height, and 0.4 s at 2 m.
   If the move is blocked, or takes longer than 0.5 s, the vault ends without a push-off.
5. **Push-off.** Once the feet clear the top, the velocity becomes:
   - *forward* (across the edge): the forward speed going into the vault plus `VaultSpeedBoost`,
     at least `VaultMinSpeed`. Sideways speed is dropped. Above `HighVaultHeight` this is reduced, falling
     linearly to `HighVaultSpeedFactor` of it for an obstacle `MaxVaultHeight` high (so 250 u/s becomes ≈ 213 u/s);
   - *up*: `VaultUpSpeed`. Vaulting over, more if needed for the hull to be past the far face before
     the feet sink back to the push-off height.

   Normal air movement then takes over, so the player arcs over the obstacle and lands behind it, or
   lands on the platform. A fast enough launch can still carry the player across a short platform.
   With `BhopSpeedCapFactor` set, the forward speed going into the vault is capped like a jump's.

6. **Prompt.** At the end of every physics tick the same checks as rule 2 run (on the ground, not vaulting
   or on a ladder). While they pass, the HUD shows `Press [Space] to Vault` (the player's `VaultPrompt` label,
   also readable as `CanVault`), so the prompt is shown exactly when a jump press would vault.
   The key name comes from the first key bound to `jump`, on the current keyboard layout. In the air the same
   label shows `Press [Space] to Grab` when a ledge is in reach (docs/ledge-grab.md).

7. **View dip and hands.** From the start of a vault, for at least 0.12 s and as long as the plant lasts, the view
   pitches down by up to `VaultViewDip` (eased in over `VaultDipInTime`), then back up over `VaultDipOutTime`.
   Only the view moves; the aim and the vault are unchanged. The `VaultStarted` signal tells the hands where
   to plant (docs/hands.md).

## Test course
Straight ahead of the spawn (x = 0), each 3 m wide:

| Obstacle | z | Height | Depth | Expected |
|---|---|---|---|---|
| `VaultLow` | −6 | 0.6 m | 0.4 m | vault |
| `VaultWaist` | −11 | 1.0 m | 0.5 m | vault |
| `VaultChest` | −16 | 1.15 m | 0.8 m | vault |

`Block1` (1 m high, 4 m deep, at x = 8, z = −12) and `Block2` (2 m high, the highest vaultable, at x = 14, z = −20)
are platforms to vault onto.

## Manual tests
- [ ] Walk toward `VaultWaist`: `Press [Space] to Vault` appears once in reach, and disappears when turning more than 30° away, backing off, jumping or vaulting.
- [ ] The vault prompt never shows in front of the 4 m `Wall` (too tall to vault) or on open floor.
- [ ] Walk up to each of `VaultLow`, `VaultWaist`, `VaultChest`, face it and press Space: the player pops up and over, landing behind it at ≈ 250 u/s.
- [ ] Same while looking level over it, straight up, or down at the feet: the player still vaults.
- [ ] Stand at the end of `VaultWaist` with only a sliver of the body in front of it: the player still vaults.
- [ ] Run into `VaultWaist` and vault: the speed readout jumps from 250 to ≈ 300 u/s.
- [ ] Bunny hop toward `VaultWaist` and press jump while landing in front of it: the player vaults and gains ≈ 50 u/s.
- [ ] Face `VaultWaist` about 20° off and vault: the player crosses it straight, not diagonally.
- [ ] Face `VaultWaist` about 45° off and press Space: normal jump.
- [ ] Press Space standing in front of the `Wall`: normal jump.
- [ ] Press Space facing `Block1` (front or side) from up to 1.4 m away: the player vaults onto it and stops on top.
- [ ] Bunny hop into `Block1` and vault: the player flies across it and lands behind it.
- [ ] Stand in front of `Block2` and press Space: the player climbs up onto it, launching at ≈ 213 u/s, and stops on top.
- [ ] Run into `Block2` and vault: the speed readout shows ≈ 255 u/s after the push-off, not 300.
- [ ] Press Space with about 1.4 m between the body and `VaultWaist`: the player lunges onto the edge and vaults.
- [ ] Press Space with about 2 m between the body and `VaultWaist`: normal jump (out of reach).
- [ ] Press Space in mid-air while looking at an obstacle: nothing happens.
- [ ] Vault while crouched: the crouched hull vaults the same way.
