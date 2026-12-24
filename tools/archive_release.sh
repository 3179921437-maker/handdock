#!/bin/bash
# 归档 HandDock 某一版本的发布产物 → releases/vX.Y.Z/
# 用法：tools/archive_release.sh v0.2.0
set -euo pipefail
V="${1:-}"
case "$V" in v[0-9]*) ;; *) echo "usage: $0 vX.Y.Z"; exit 2;; esac
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
B="$ROOT/UnityMolVR/Builds"
D="$ROOT/releases/$V"

if ! git -C "$ROOT" rev-parse -q --verify "refs/tags/$V" >/dev/null; then
  echo "WARN: git tag $V 不存在——先 git tag $V 再归档（继续处理二进制）"
fi
mkdir -p "$D"
for f in "HandDock-$V.apk" "HandDock-$V-Windows.zip" "HandDock-$V-macOS.zip"; do
  src="$B/$f"
  [ -f "$src" ] || { echo "MISSING $src"; exit 1; }
  if [ ! -e "$D/$f" ]; then ln "$src" "$D/$f" 2>/dev/null || cp "$src" "$D/$f"; fi
done
( cd "$D" && shasum -a 256 "HandDock-$V.apk" "HandDock-$V-Windows.zip" "HandDock-$V-macOS.zip" > SHA256SUMS && cat SHA256SUMS )
echo "== archived to $D"
echo "下一步：写 $D/RELEASE.md，并在 releases/README.md 的版本一览加一行"
