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
| rifle_aim_turn_right | Soldier_Rifle_Aim | keep | | not used yet |

| walk_back | Soldier_Walk_Backwards | loop | `--auto-trim --arm-swing 14 --bone-offset LeftForeArm:x:14 --bone-offset RightForeArm:x:14` (arms hung dead straight: leg-driven swing + slight elbow bend) | 0.77 m/s |
| strafe_left | Soldier_Strafe_Left | loop | `--auto-trim --min-foot-gap 0.2 --bone-offset LeftArm:y:-20 --bone-offset RightArm:y:20` (crossing steps: legs spread only on frames where the feet get closer than 20 cm; arms held out from the body) | 0.60 m/s (stripped travel) |
| strafe_right | mirrored strafe_left | loop | `tools/blender/mirror_animation.py` | 0.60 m/s |

Native speed = the travel the tool removed (`root_speed_mps`), or for in-place clips the
planted-foot slide measured by `tools/blender/measure_stride_speed.py`; it goes into
`scripts/Characters/AnimationClips.cs` so playback speed matches movement speed.

Note: meshy exports can contain every clip attached to the character (the jog
export held ten, including the presets above). `extract_animation.py` picks the clip
matching the file name, or `--action NAME`, and writes only that one.

## Directional movement while aiming
Sideways and diagonal movement use the **walk / backpedal clips with the legs turned**
toward the movement (`scripts/Characters/LowerBodyTwistModifier.cs`, up to 75 deg, spine
counter-turns so the chest keeps facing the aim). The meshy strafes are kept but unused:
they barely move the feet sideways, so any strafe speed looked like a moonwalk.
walk, walk_back and the strafes were retimed with `tools/blender/retime_animation.py` to
a 1.0 s stride starting on a left-foot plant (walk_back: 2 strides, now 1.11 m/s;
strafes now 1.17 m/s), so they can be blended in step.
