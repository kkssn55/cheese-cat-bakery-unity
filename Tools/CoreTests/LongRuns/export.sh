#!/usr/bin/env bash
set -euo pipefail
# Run from a clone of PR 32 with the reviewed commit of PR 31 also fetched.
tools="$(cd "$(dirname "$0")" && pwd)"
out="${1:?Pass an empty scratch directory outside the Unity repository}"
mkdir -p "$out"
out="$(cd "$out" && pwd)"
for id in 31 32; do
    case "$id" in
        31) sha=097db7ce44dd2b19c20ead5c006839c7e5087865; define=V5;;
        32) sha=c5565094b7088b2bf6a68c23902330d282f6da14; define=V1;;
    esac
    dest="$out/out$id"
    mkdir "$dest"
    git archive "$sha" Assets/Scripts/Core Assets/Tests/EditMode Tools/CoreTests/CoreTests.csproj | tar -x -C "$dest"
    (
        cd "$dest"
        cp "$tools/Export.cs" Tools/CoreTests/Program.cs
        if [[ $id = 31 ]]; then
            sed -i 's/restored=s;$/restored=s; Archive.Store(s);/' Assets/Scripts/Core/ShopRestore.cs
        else
            sed -i 's/restored = new BakeryBusiness(record.Copy());/restored = new BakeryBusiness(record.Copy()); Archive.Store(restored);/' Assets/Scripts/Core/BakeryBusiness.cs
        fi
        grep -Fq 'Archive.Store(' Assets/Scripts/Core/*.cs
        dotnet run --project Tools/CoreTests -c Release -p:DefineConstants="$define" -p:NuGetAudit=false -- --noresult --workers=0 >"../export-$id.log" 2>&1 || { tail -35 "../export-$id.log"; exit 1; }
        tail -10 "../export-$id.log"
    )
done
