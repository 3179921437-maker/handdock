#!/bin/bash
# ============================================================================
# HandDock 统一回归入口
#
# 为什么需要它：工程里有 38 个 Editor 自检入口，原本每个都要手敲一长串
#   Unity -batchmode -projectPath ... -executeMethod XxxTest.Run -quit
# 改一行代码就要跑一遍回归时，手敲是不可能坚持的 —— 不坚持就等于没有测试。
# 这个脚本把「跑哪个、怎么判、怎么汇总」固定下来。
#
# 用法：
#   ./run_tests.sh              # 跑核心回归（默认，约 3-5 分钟）
#   ./run_tests.sh all          # 跑全部（含出包，很慢）
#   ./run_tests.sh fast         # 只跑纯逻辑测试（最快，不渲染）
#   ./run_tests.sh FlowTest     # 只跑指定测试
#   ./run_tests.sh --list       # 列出所有可跑测试
#
# 退出码：0 = 全过；1 = 有失败；2 = 环境问题（Unity 不在/工程不对）
# ============================================================================
set -uo pipefail

PROJ="$(cd "$(dirname "$0")" && pwd)"
UNITY="/Applications/Unity/Unity.app/Contents/MacOS/Unity"
LOGDIR="$PROJ/Logs/regress"
STAMP="$(date +%Y%m%d-%H%M%S)"
SUMMARY="$LOGDIR/regress-$STAMP.txt"

# ---- 测试清单 ---------------------------------------------------------------
# 格式：类名|是否需渲染(1=需要,0=可 -nographics)|说明
TESTS_CORE=(
  "FlowTest|1|关卡链路：选关→进关→移动→判分→换关→回选关"
  "SelectScreenTest|1|选关任务板：四卡结构/文案/成绩刷新/重入"
  "ScaleJourneyTest|1|序章·尺度之旅：启动即入→点3D目标→dive/reveal→走完进选关"
  "UiCheck|1|版面：所有文本不溢出、不重叠、不出屏"
  "PixelCheck|1|像素分层：能量云/发光/幽灵/撞入口袋"
  "TermsTest|1|五项能量分解之和 == 总分"
  "InteractionTest|1|关键接触：氢键数字与虚线渲染"
  "TutorialTest|1|三步引导 0→1→2→3"
  "OrbitTest|1|视角旋转 40° 画面变化 / 转回 0%"
  "EnergyColorTest|1|逐原子染色上色/还原且不改分数"
  "ClickCheck|1|结果面板按钮射线命中"
  "UiClickTest|1|结果面板按钮真实点击生效"
  "ResultCheck|1|结果面板尺寸/文案/重开收起"
  "HintTest|1|进关提示文案与版面"
  "LearningReportTest|1|学习档案·监管台：落库/达标/清空/版式"
  "AnimTest|1|动画层 45 项（错峰/黑幕/生长/脉冲/幽灵/呼吸）"
  "StatsCheck|1|运行时自检面板几何+像素"
  "FeedbackTest|1|判分反馈（达标弹/未达标抖）"
  "XrLayoutTest|1|XR 世界空间画布几何"
  "AutoDockTest|1|算法试摆：搜索→SetPose 一致性"
)

TESTS_FAST=(
  "Verify|0|基础构建校验"
  "ScoreCheck|0|打分函数与 Python 参考实现一致"
)

TESTS_SLOW=(
  "BasinTest|1|口袋附近 400 位姿分布"
  "LandscapeTest|1|能量景观 + 权重敏感性"
  "ReDockTest|1|自对接评估（3 种子 × 6 重启）"
  "PerfCheck|1|第 4 关 22812 原子性能实测"
  "ClipSweep|1|裁剪/近远平面扫描"
  "ScaleTest|1|规模扫描"
  "LoopTest|1|闭环实验"
  "OrientTest|1|朝向敏感性"
  "MoveTest|1|平移敏感性"
)

# ---- 参数解析 ---------------------------------------------------------------
MODE="core"
PICK=()
for a in "$@"; do
  case "$a" in
    --list) MODE="list" ;;
    all)    MODE="all" ;;
    fast)   MODE="fast" ;;
    slow)   MODE="slow" ;;
    -*)     echo "未知选项: $a"; exit 2 ;;
    *)      PICK+=("$a") ;;
  esac
done

if [ "$MODE" = "list" ]; then
  echo "核心回归 (core，默认)："
  printf '  %-16s %s\n' "TEST" "说明"
  for t in "${TESTS_CORE[@]}"; do
    IFS='|' read -r n r d <<< "$t"; printf '  %-16s %s\n' "$n" "$d"
  done
  echo "快速 (fast)："
  for t in "${TESTS_FAST[@]}"; do IFS='|' read -r n r d <<< "$t"; printf '  %-16s %s\n' "$n" "$d"; done
  echo "慢速 (slow)："
  for t in "${TESTS_SLOW[@]}"; do IFS='|' read -r n r d <<< "$t"; printf '  %-16s %s\n' "$n" "$d"; done
  exit 0
fi

# ---- 环境检查 ---------------------------------------------------------------
[ -x "$UNITY" ] || { echo "找不到 Unity: $UNITY"; exit 2; }
[ -d "$PROJ/Assets" ] || { echo "不像 Unity 工程: $PROJ"; exit 2; }
mkdir -p "$LOGDIR"

# ---- 选测试集 ---------------------------------------------------------------
SELECTED=()
if [ ${#PICK[@]} -gt 0 ]; then
  for p in "${PICK[@]}"; do
    found=0
    for t in "${TESTS_CORE[@]}" "${TESTS_FAST[@]}" "${TESTS_SLOW[@]}"; do
      IFS='|' read -r n r d <<< "$t"
      if [ "$n" = "$p" ]; then SELECTED+=("$t"); found=1; break; fi
    done
    if [ $found -eq 0 ]; then
      # 允许跑清单外的类（例如临时新增的测试）
      if [ -f "$PROJ/Assets/Editor/$p.cs" ]; then
        SELECTED+=("$p|1|（清单外）")
      else
        echo "未知测试: $p（用 --list 看清单）"; exit 2
      fi
    fi
  done
else
  case "$MODE" in
    core) SELECTED=("${TESTS_CORE[@]}") ;;
    fast) SELECTED=("${TESTS_FAST[@]}") ;;
    slow) SELECTED=("${TESTS_SLOW[@]}") ;;
    all)  SELECTED=("${TESTS_FAST[@]}" "${TESTS_CORE[@]}" "${TESTS_SLOW[@]}") ;;
  esac
fi

# ---- 跑 ---------------------------------------------------------------------
: > "$SUMMARY"
{
  echo "HandDock 回归测试  $STAMP"
  echo "工程: $PROJ"
  echo "测试数: ${#SELECTED[@]}"
  echo "----------------------------------------"
} | tee -a "$SUMMARY"

PASS=0; FAIL=0; SKIP=0; FAILED_NAMES=()

for entry in "${SELECTED[@]}"; do
  IFS='|' read -r name render desc <<< "$entry"
  log="$LOGDIR/${STAMP}-${name}.log"
  flags=(-batchmode -projectPath "$PROJ" -executeMethod "${name}.Run" -quit -logFile "$log")
  [ "$render" = "0" ] && flags+=(-nographics)

  printf '  %-16s ' "$name"
  start=$(date +%s)
  "$UNITY" "${flags[@]}" >/dev/null 2>&1
  rc=$?
  dur=$(( $(date +%s) - start ))

  # 判读：先找 RESULT xxx=PASS/FAIL，再退回找「判定 ... PASS/FAIL」
  verdict="UNKNOWN"
  if grep -qE "RESULT [a-z]+=PASS|判定 .*PASS" "$log" 2>/dev/null; then
    verdict="PASS"
  fi
  if grep -qE "RESULT [a-z]+=FAIL|判定 .*FAIL|  FAIL  " "$log" 2>/dev/null; then
    verdict="FAIL"
  fi
  # 有异常/编译错就是失败，别被旧日志骗
  if grep -qE "error CS[0-9]+|NullReferenceException|Unhandled Exception|Aborting batchmode" "$log" 2>/dev/null; then
    verdict="FAIL"
  fi
  if [ $rc -ne 0 ] && [ "$verdict" != "PASS" ]; then verdict="FAIL"; fi
  if [ "$verdict" = "UNKNOWN" ] && [ $rc -eq 0 ]; then verdict="PASS"; fi

  case "$verdict" in
    PASS) PASS=$((PASS+1)); echo "PASS  (${dur}s)" ;;
    FAIL) FAIL=$((FAIL+1)); FAILED_NAMES+=("$name"); echo "FAIL  (${dur}s)  → $log" ;;
    *)    SKIP=$((SKIP+1)); echo "???   (${dur}s)  → $log" ;;
  esac
  printf '%-16s %-6s %3ss  %s\n' "$name" "$verdict" "$dur" "$desc" >> "$SUMMARY"
done

# ---- 汇总 -------------------------------------------------------------------
{
  echo "----------------------------------------"
  echo "PASS=$PASS  FAIL=$FAIL  未判定=$SKIP"
  if [ ${#FAILED_NAMES[@]} -gt 0 ]; then
    echo "失败: ${FAILED_NAMES[*]}"
    echo "日志目录: $LOGDIR"
  fi
} | tee -a "$SUMMARY"

[ $FAIL -eq 0 ] && exit 0 || exit 1
