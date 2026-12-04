#!/bin/bash
# Usage: ./roslyn.sh <GameMod dir> <out.dll>   (needs OLPATH; builds like Visual Studio: Roslyn csc, csproj Compile order)
set -e
cd "$1"
M=$OLPATH/Overload_Data/Managed
R=()
for d in Assembly-CSharp Assembly-CSharp-firstpass DotNetZip Newtonsoft.Json Rewired_Core UnityEngine.AudioModule UnityEngine.CoreModule UnityEngine UnityEngine.IMGUIModule UnityEngine.Networking UnityEngine.ParticleSystemModule UnityEngine.PhysicsModule UnityEngine.UnityWebRequestModule UnityEngine.UnityWebRequestWWWModule UnityEngine.UNETModule; do R+=("-r:$M/$d.dll"); done
L=()
for f in Core/Resources/lang/*.txt; do [ -e "$f" ] && L+=("-resource:$f,GameMod.Resources.lang.$(basename "$f")"); done
mapfile -t F < <(grep -o 'Compile Include="[^"]*"' GameMod.csproj | sed 's/Compile Include="//;s/"$//;s#\\#/#g')
csc -nologo -warn:0 "${R[@]}" -r:0Harmony.dll -target:library -resource:Core/Resources/meshes,GameMod.Resources.meshes "${L[@]}" -out:"$2" "${F[@]}"
