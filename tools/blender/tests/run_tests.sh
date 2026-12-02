#!/usr/bin/env bash
# Self-test for the Blender cleanup pipeline. Usage: tools/blender/tests/run_tests.sh
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
tmp="$(mktemp -d)"
blender -b -P "$here/make_test_model.py" -- "$tmp/broken.glb" >/dev/null 2>&1
blender -b -P "$here/../clean_model.py" -- --input "$tmp/broken.glb" --output "$tmp/clean.glb" 2>&1 | grep CLEAN_MODEL_REPORT | cut -c20- | python3 -m json.tool
blender -b -P "$here/verify_clean.py" -- "$tmp/clean.glb" 2>&1 | grep VERIFY
