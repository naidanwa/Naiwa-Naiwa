#!/usr/bin/env bash
set -euo pipefail
tests="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d)"
trap 'rm -r -- "$work"' EXIT
cp "$tests/CheckFocus.cs" "$tests/../源码/FocusSession.cs" "$work/"
echo '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><RestoreSources></RestoreSources></PropertyGroup></Project>' > "$work/Check.csproj"
"${DOTNET_BIN:-dotnet}" run --project "$work/Check.csproj" --configuration Release
python3 - "$tests" <<'PY'
from pathlib import Path
from xml.etree import ElementTree as ET
import sys
source = Path(sys.argv[1]).parent / '源码'
code = (source / 'PetSettings.cs').read_text(encoding='utf-8-sig')
xml = code.split('private const string Layout = @"',1)[1].split('";',1)[0]
controls = [e.get('Name') for e in ET.fromstring(xml).iter()]
for name in ('Focus15','Focus25','Focus45','FocusLengths','FocusHint','FocusEnd','FocusCountdown','FocusToggle','FocusFill','FocusSummary'):
    assert controls.count(name) == 1, name
print('PASS: settings XAML XML and focus control names. No Windows runtime or audio output tested here.')
PY
