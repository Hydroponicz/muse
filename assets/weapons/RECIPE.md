# Weapon recipes

Source: meshy.ai image-to-3D exports (kept outside the repo). Prepared with
`tools/blender/prepare_weapon.py` (real size, muzzle along Godot -Z, origin at the right-hand
grip, parts cut off as separate meshes, named attachment points as empty nodes). Cut boxes and
markers were picked from `tools/blender/render_weapon_grid.py` renders.

Nodes in each .glb: the weapon body, separate parts (`Magazine`, `Optic`) and markers:
`Muzzle` (shots start here), `GripR` (right hand, = origin), `GripL` (support hand),
`MagWell` (magazine attach point), `OpticMount` (top rail), `Stock` (rifle shoulder point).

| Weapon | Source | Length | Command options |
|---|---|---|---|
| rifle | Rifle_001 (meshy kept a red dot despite "no optic") | 0.85 m (carbine) | `--length 0.85 --cut Magazine:-0.10:0.016:-1:-0.025 --cut Optic:-0.075:0.022:0.104:1 --marker Muzzle:-0.425:0.073 --marker GripR:0.117:-0.047 --marker GripL:-0.187:0.06 --marker MagWell:-0.023:-0.025 --marker OpticMount:-0.018:0.106 --marker Stock:0.424:0.02 --origin GripR` |
| pistol | Pistol | 0.19 m | `--length 0.19 --cut Magazine:0.035:0.09:-1:-0.0515 --mag-body Magazine:0.0614:-0.052:-0.25:0.97:0.072:0.026:0.018 --marker Muzzle:-0.094:0.044 --marker GripR:0.059:-0.016 --marker GripL:0.061:-0.022 --marker MagWell:0.0614:-0.052 --marker OpticMount:0.026:0.055 --origin GripR` (magazine = cut base plate + a box body built inside the grip) |

The rifle's cut-off red dot (`Optic`) becomes the first optic attachment (modular weapons, GDD 3.0).
