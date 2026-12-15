#!/bin/bash
# pipeline/setup.sh — 一键建立本地科学计算环境（conda/mamba，独立目录，不污染系统）
# 依赖: micromamba；没有就下 https://micro.mamba.pm/api/micromamba/osx-arm64/latest
set -euo pipefail
cd "$(dirname "$0")"
MM="${MICROMAMBA:-}"
if [ -z "$MM" ]; then
  for c in micromamba "$HOME/.local/bin/micromamba" /tmp/mm2/bin/micromamba; do
    command -v "$c" >/dev/null 2>&1 && MM="$(command -v "$c")" && break
    [ -x "$c" ] && MM="$c" && break
  done
fi
[ -n "$MM" ] || { echo "找不到 micromamba，先安装它：curl -Ls https://micro.mamba.pm/api/micromamba/osx-arm64/latest | tar -xj -C /tmp bin/micromamba" >&2; exit 1; }
echo "[pipeline] 用 $MM 建环境 ./_env（env.yml）"
"$MM" create -y -p ./_env -f env.yml
echo
echo "[pipeline] 就绪：$(pwd)/_env"
"$PWD/_env/bin/python" -c "import rdkit,openbabel,meeko,vina;print('rdkit',rdkit.__version__,'| openbabel/vina/meeko OK')"
echo "用法： ./_env/bin/python xxx.py   或   ./_env/bin/vina --help"
