#!/usr/bin/env bash
# 《回廊之诗》本地一键打包 APK
# 前置条件：
#   1. 本机安装 Unity Hub + Unity 2022.3.20f1 + Android Build Support（含 JDK/SDK/NDK）
#   2. Unity 已登录并激活许可证（Personal 免费即可）
# 用法：
#   ./build_apk_local.sh "/path/to/Unity"   # 参数为 Unity Editor 可执行文件绝对路径
# 产物：build/Android/回廊之诗.apk
set -euo pipefail

UNITY="${1:-}"
if [[ -z "$UNITY" || ! -x "$UNITY" ]]; then
  echo "用法: $0 <Unity Editor 可执行文件路径>"
  echo "示例(macOS): $0 '/Applications/Unity/Hub/Editor/2022.3.20f1/Unity.app/Contents/MacOS/Unity'"
  echo "示例(Linux): $0 '/opt/Unity/Editor/Unity'"
  exit 1
fi

cd "$(dirname "$0")"
echo "==> 构建《回廊之诗》Android APK"
"$UNITY" -quit -batchmode -nographics \
  -projectPath "$(pwd)" \
  -executeMethod Huilang.Editor.BuildScript.BuildAndroidCLI \
  -logFile "$(pwd)/build/unity_build.log"

APK="$(pwd)/build/Android/回廊之诗.apk"
if [[ -f "$APK" ]]; then
  echo "✅ 构建成功: $APK"
  ls -lh "$APK"
else
  echo "❌ 未找到 APK，请查看 build/unity_build.log"
  exit 1
fi
