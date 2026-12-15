#!/usr/bin/env bash
set -euo pipefail
tests="$(cd "$(dirname "$0")" && pwd)"
dir="$(mktemp -d)"
trap 'rm -r -- "$dir"' EXIT
cp "$tests/CheckJournal.cs" "$tests/../源码/CompanionProgress.cs" "$dir/"
cat > "$dir/CheckJournal.csproj" <<'XML'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <RestoreSources></RestoreSources>
  </PropertyGroup>
</Project>
XML
"${DOTNET_BIN:-dotnet}" run --project "$dir/CheckJournal.csproj" --configuration Release -- "$dir"
python3 - "$tests/../源码" <<'PY'
import re, sys
from pathlib import Path
from xml.etree import ElementTree as ET
src=Path(sys.argv[1])
keys=re.findall(r'new JournalMilestone\("([^"]+)"', (src/'CompanionProgress.cs').read_text(encoding='utf-8-sig'))
layout=(src/'PetSettings.cs').read_text(encoding='utf-8-sig').split('private const string Layout = @"', 1)[1].split('";',1)[0]
root=ET.fromstring(layout)
grid=next(x for x in root.iter() if x.get('Name')=='JournalStickers')
resources=[x.get('{http://schemas.microsoft.com/winfx/2006/xaml}Key') for x in grid.iter() if x.tag.endswith('}DrawingImage')]
assert sorted(resources)==sorted(keys) and len(set(keys))==6
assert int(grid.get('Rows'))*int(grid.get('Columns'))==6
print('PASS: six distinct vector resources with matching identifiers (XML only, not WPF).')
PY
