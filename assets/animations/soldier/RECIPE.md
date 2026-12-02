# Soldier animation recipes

Source files are meshy.ai exports (~10 MB each, model included); they are kept
outside the repo. Each clip here was produced with `tools/blender/extract_animation.py`:

| Clip | Source | Mode | Extra options | Native speed |
|---|---|---|---|---|
| idle | Soldier_Combat_Idle | loop | `--bone-offset RightArm:x:-40 --bone-offset RightArm:y:12 --bone-offset LeftArm:y:-6 --bone-offset neck:x:8` (right arm was held out raised; head looked down) | 0 |
| walk | Soldier_Walk (Mixamo-named rig, auto-renamed) | loop | `--auto-trim --bone-offset neck:x:16 --bone-offset LeftArm:y:8` (clip ran ~1/12 stride past two strides: trimmed to one clean stride; neck craned forward; left hand brushed thigh) | 1.0 m/s |
| sprint | Soldier_Sprint | loop | | 6.2 m/s (in place; assumed) |
| crouch_idle | Soldier_Crouch_Idle | loop | | 0 |
| crouch_walk | Soldier_Crouch_Walk | loop | | 1.51 m/s |
| slide | Soldier_Slide | oneshot | | (timed to the gameplay slide) |
| rifle_aim_turn_right | Soldier_Rifle_Aim | keep | | not used yet |

Native speed = the travel the tool removed (`root_speed_mps`); it goes into
`scripts/Characters/AnimationClips.cs` so playback speed matches movement speed.
