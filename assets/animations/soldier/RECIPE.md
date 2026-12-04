# Soldier animation recipes

Source files are meshy.ai exports (~10 MB each, model included); they are kept
outside the repo. Each clip here was produced with `tools/blender/extract_animation.py`:

| Clip | Source | Mode | Extra options | Native speed |
|---|---|---|---|---|
| idle | Soldier_Combat_Idle | loop | `--bone-offset RightArm:x:-40 --bone-offset RightArm:y:12 --bone-offset LeftArm:y:-6 --bone-offset neck:x:8` (right arm was held out raised; head looked down) | 0 |
| walk | Soldier_Jog export, meshy preset "Walking" | loop | `--action Walking_Armature` (replaced the generated walk, which looked unnatural) | 1.41 m/s (measured), plays alone at 1.4 m/s |
| run | Soldier_Jog export, meshy preset "Running" | loop | `--action Running_Armature` (used instead of the generated Jog_001: stiff neck, slow) | 4.77 m/s (measured), plays alone at 3.8 m/s |
| sprint | Soldier_Jog export, meshy preset "Running" | loop | `--action Running_Armature --bone-offset Spine02:x:-6` (extra forward lean). Replaced the meshy "RunFast" sprint: cartoonish (arms flung wide, huge leaps) and authored for 3.6 m/s, so it played 1.7x fast and looked frantic | 4.77 m/s, plays alone at 6.2 m/s (1.3x) |
| crouch_idle | Soldier_Crouch_Idle | loop | | 0 |
| crouch_walk | Soldier_Crouch_Walk | loop | | 1.51 m/s |
| slide | Soldier_Slide | oneshot | | (timed to the gameplay slide) |
| rifle_aim_turn_right | Soldier_Rifle_Aim | keep | | not used (a turn, not a steady aim) |
| rifle_idle | Soldier_Rifle_Idle | loop | | 0 (low ready; hands placed on the weapon by hand IK) |
| rifle_aim | Soldier_Rifle_Aim_002 | loop | | 0 (wide stance, head down: posture fixed later) |
| rifle_high_ready | Soldier_Rifle_Highready_001 | loop | | 0 |
| pistol_aim | Soldier_Pistol_Aim_001 | loop | | 0 (hands cross: hand IK onto the grip) |
| pistol_reload | Soldier_Pistol_Reload_001 | oneshot | | flailing: not used, reload is procedural |
| rifle_reload | Soldier_Rifle_Reload_001 | oneshot | | hands go to the head: not used, reload is procedural |

| walk_back | Soldier_Walk_Backwards | loop | `--auto-trim --arm-swing 14 --bone-offset LeftForeArm:x:14 --bone-offset RightForeArm:x:14` (arms hung dead straight: leg-driven swing + slight elbow bend) | 0.77 m/s |
| strafe_right | Soldier_Strafe_Right (2nd attempt) | loop | `--auto-trim --damp-fore-aft 0.75 --min-foot-gap 0.2 --bone-offset LeftArm:y:-12 --bone-offset RightArm:y:12`, then `retime_animation.py --strides 1 --stride-seconds 1.0 --align-foot LeftToeBase` (planted foot dragged fore/aft ±30 cm: "shimmy"; legs crossed; arms out) | 0.48 m/s sideways (placeholder) |
| strafe_left | mirrored strafe_right | loop | `mirror_animation.py`, then the same retime | 0.48 m/s sideways (placeholder) |

| downed | Soldier_Downed | loop | `--auto-trim --bone-offset Spine02:x:-10 --bone-offset Spine01:x:-8` (back was arched: "hump"), then `ground_fix.py --mode constant` (body floated 27 cm above the floor) | lying |
| going_down | Soldier_GoingDown | oneshot | then `ground_fix.py --mode per-frame` (floated 12-39 cm) | one-shot, ends lying |
| stabilise | Soldier_Revive | loop | `--auto-trim`, `ground_fix.py --mode constant` (placeholder: reads a bit like kneeling in pain) | kneeling |
| prone_idle | Soldier_Prone_Idle_001 | loop | then `ground_fix.py --mode constant` (floated 12 cm). Propped on elbows, hands together: hand IK puts them on the weapon | lying |
| prone_crawl | Soldier_Prone_Movement_001 | loop | then `ground_fix.py --mode per-frame` (floated 17-24 cm). Hips rise a lot mid-stride (placeholder) | speed measured when prone is built |
| going_prone | Soldier_GoingProne | oneshot | then `ground_fix.py --mode per-frame` (floated 9-27 cm). Ends in a push-up (arms straight): blends into prone_idle. Moves ~1 m forward | one-shot |
| exiting_prone | Soldier_Exiting_Prone | oneshot | then `ground_fix.py --mode per-frame` (floated 1-16 cm). Ends standing, hands up | one-shot |
| hit_flinch | Soldier_Flinch_001 | oneshot | (ground ok). Head/shoulder duck; game uses the first 75% at 1.7x, mixed in at 70% | one-shot |
| hit_leg | Soldier_LegHit_001 | oneshot | (ground ok). Drops into a near-squat; same use | one-shot |
| hit_stagger | Soldier_Stagger_001 | oneshot | (ground ok). Theatrical (big lean back, arms fly); same use, strong torso hits only | one-shot |

Native speed = the travel the tool removed (`root_speed_mps`), or for in-place clips the
planted-foot slide measured by `tools/blender/measure_stride_speed.py`; it goes into
`scripts/Characters/AnimationClips.cs` so playback speed matches movement speed.

Note: meshy exports can contain every clip attached to the character (the jog
export held ten, including the presets above). `extract_animation.py` picks the clip
matching the file name, or `--action NAME`, and writes only that one.

## Directional movement while aiming
Sideways and diagonal movement use the **walk / backpedal clips with the legs turned**
part of the way toward the movement (`scripts/Characters/LowerBodyTwistModifier.cs`,
60% of the movement angle, spine counter-turns so the chest keeps facing the aim), blended
with the placeholder strafes. Strafes still slide (~0.7-0.9 m/s at 1.2 m/s): a proper strafe
(mocap or the rifle set in task 1.6) is on the polish backlog.
walk, walk_back and the strafes were retimed with `tools/blender/retime_animation.py` to
a 1.0 s stride starting on a left-foot plant (walk_back: 2 strides, now 1.11 m/s;
strafes now 1.17 m/s), so they can be blended in step.
