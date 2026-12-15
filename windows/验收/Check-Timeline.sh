#!/usr/bin/env bash
set -euo pipefail
tests="$(cd "$(dirname "$0")" && pwd)"
temp="$(mktemp -d)"
trap 'rm -r -- "$temp"' EXIT
dotnet_bin="${DOTNET_BIN:-dotnet}"
python3 - "$tests" "$temp" <<'PY'
from pathlib import Path
import sys
tests,temp=map(Path, sys.argv[1:])
def head(name, marker):
 return ((tests.parent/'源码'/name).read_text(encoding='utf-8-sig')).split(marker,1)[0]
code=head('ShiftHandoff.cs','internal sealed class ShiftScene')
code=code.replace('using System.Windows;\n','').replace('using System.Windows.Media;\n','').replace('using System.Windows.Media.Imaging;\n','')
p=(tests.parent/'源码'/'Naidan.cs').read_text(encoding='utf-8-sig')
for member in ['internal static double Limit', 'internal static double Ease']:
 assert member in p
base=(tests.parent/'源码'/'SoftBody.cs').read_text(encoding='utf-8-sig')
egg_line=next(x.strip() for x in base.splitlines() if 'const double FrogHeight' in x)
center_line='\n'.join(next(x.strip() for x in p.splitlines() if member in x) for member in ('const double BodyCenter', 'const double FrogFreeStandOffset'))
size_line=next(x.strip() for x in p.splitlines() if "const int SceneSize" in x)
helpers=p[p.index('    internal static double Limit'):p.index('internal sealed class Motion')].replace('\n}\n','\n')
(temp/'Timeline.cs').write_text(code+'\ninternal static class EggBody { '+egg_line+' }\ninternal static class Naidan {\n'+center_line+'\n'+size_line+'\n'+helpers+'\n}\n')
(temp/'CheckTimeline.cs').write_bytes((tests/'CheckTimeline.cs').read_bytes())
(temp/'Qa.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><RestoreSources></RestoreSources></PropertyGroup></Project>')
PY
"$dotnet_bin" run --project "$temp/Qa.csproj" --configuration Release
