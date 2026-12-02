#!/usr/bin/env bash
# Muse asset pipeline: clean a generated model and render before/after previews.
#   tools/blender/process.sh <input.glb> <output.glb> [extra clean_model.py options]
# Example:
#   tools/blender/process.sh assets/raw/soldier.glb assets/characters/soldier.glb --height 1.8
# Writes <output>.report.json and previews to <output dir>/previews/<name>_{before,after}_*.png
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
in="$1"; out="$2"; shift 2
name="$(basename "${out%.*}")"
# Rendering needs a display; use a virtual one on headless machines.
render=(blender)
if [ -z "${DISPLAY:-}" ] && command -v xvfb-run >/dev/null; then render=(xvfb-run -a -s "-screen 0 1280x1024x24" blender); fi
previews="$(dirname "$out")/previews"

blender -b -P "$here/clean_model.py" -- --input "$in" --output "$out" "$@" 2>&1 \
  | grep -E "CLEAN_MODEL_REPORT|Error|Traceback" | sed 's/^CLEAN_MODEL_REPORT /report: /'
mkdir -p "$previews" && touch "$previews/.gdignore"  # Godot: do not import previews
for stage in before after; do
  src="$in"; [ "$stage" = after ] && src="$out"
  "${render[@]}" -b -P "$here/render_preview.py" -- --input "$src" --out-dir "$previews" --prefix "${name}_${stage}_clay" --clay >/dev/null 2>&1
  "${render[@]}" -b -P "$here/render_preview.py" -- --input "$src" --out-dir "$previews" --prefix "${name}_${stage}" >/dev/null 2>&1
done
echo "previews: $previews"
