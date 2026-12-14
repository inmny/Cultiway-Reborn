#!/usr/bin/env bash
# 使用与游戏一致的 Unity 2022.3.60f1 资源工程，单独构建地图计算资源。
set -euo pipefail
root=$(cd "$(dirname "$0")/../.." && pwd)
project=${1:?请提供 Unity 资源工程路径}
editor=${2:?请提供 Unity 编辑器路径}
mkdir -p "$project/Assets/Cultiway/Shaders" "$project/Assets/Editor"
cp "$root/Content/ShaderSources/Diffuse.compute" "$project/Assets/Cultiway/Shaders/"
cp "$root/Scripts/ShaderBuild/BuildField.cs.txt" "$project/Assets/Editor/BuildField.cs"
"$editor" -batchmode -nographics -quit -projectPath "$project" -executeMethod BuildField.Build -logFile "$project/BuildField.log"
cp "$project/Build/StandaloneLinux64/cultiway_fields_linux" "$root/Content/AssetBundles/"
cp "$project/Build/StandaloneWindows64/cultiway_fields_windows" "$root/Content/AssetBundles/"
cp "$project/Build/StandaloneOSX/cultiway_fields_osx" "$root/Content/AssetBundles/"
