#!/usr/bin/env bash
set -euo pipefail
testdir="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d)"
trap 'rm -r -- "$work"' EXIT
cp "$testdir/CheckUpdates.cs" "$testdir/../源码/ReleaseFeed.cs" "$testdir/../源码/UpdateSession.cs" "$work"
cat > "$work/Check.csproj" <<'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>5</LangVersion>
    <RestoreSources></RestoreSources>
    <NoWarn>$(NoWarn);SYSLIB0014</NoWarn>
  </PropertyGroup>
</Project>
EOF
echo '<configuration><packageSources><clear /></packageSources></configuration>' > "$work/NuGet.Config"
"${DOTNET_BIN:-dotnet}" run --project "$work/Check.csproj" --configuration Release -- "$work/fixture"
python3 - "$testdir" <<'PY'
from pathlib import Path
from xml.etree import ElementTree as ET
import sys
src=Path(sys.argv[1]).parent/'源码'
def read(name): return (src/name).read_text('utf-8-sig')
panel=read('PetSettings.cs')
xml=panel.split('private const string Layout = @"',1)[1].split('";',1)[0]
names=[n.get('Name') for n in ET.fromstring(xml).iter()]
for key in ['CheckNow','VersionLabel','ReleasePage','UpdateStatus','UpdateDetails','UpdateSwitch','SystemTab','UsageNotice']:
    assert names.count(key) == 1, key
assert 'ReleaseFeed.Page : next.Link' in panel
assert 'AllowAutoRedirect = false' in read('ReleaseFeed.cs')
assert 'UseDefaultCredentials = false' in read('ReleaseFeed.cs')
assert 'MODERN_WINDOWS' in read('Build.ps1')
assert 'positionFile, "updates"' in read('UpdateUI.cs')
assert '0.4.2-preview' in read('Naidan.cs')
assert '#define PetVersion "0.4.2"' in read('WindowsSetup.iss')
assert 'Naidanwa-{#PetVersion}-preview-Windows-x64-setup' in read('WindowsSetup.iss')
ET.fromstring(read('WindowsModern.manifest'))
ET.fromstring(read('WindowsModern.config'))
print('PASS: update controls, links, settings isolation, manifest and packaging contract (static).')
PY
