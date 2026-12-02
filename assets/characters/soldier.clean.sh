#!/usr/bin/env bash
# Recipe for assets/characters/soldier.glb (re-run after changing the raw file or the pipeline).
# Source: meshy.ai image-to-3D, T-pose, rigged in meshy (24 bones, no finger bones).
# - welds texture-seam splits and rebuilds normals (fixes creased shading)
# - Taubin-smooths the head band (fixes the melted face/jaw, keeps texture)
# - removes the chin spike (sliver detection) and scales to 1.8 m
cd "$(dirname "$0")/../.."
tools/blender/process.sh assets/raw/soldier_tpose_rigged.glb assets/characters/soldier.glb \
  --height 1.8 --merge-distance 0.00002 --rebuild-normals \
  --smooth-region 0.83:1.0 --smooth-iterations 15
