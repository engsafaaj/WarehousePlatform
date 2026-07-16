#!/usr/bin/env bash
# Publish the API, inject the live appsettings.Production.json (from gitignored secrets), and deploy to
# MonsterASP.NET via WebDeploy (ADR-0015/0016). Run from a Windows machine with Web Deploy V3 installed.
# Prereqs (gitignored, never committed): constring.txt, deploy/pilot-secrets.env, the *.publishSettings.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"; cd "$ROOT"

PROFILE=$(ls *.publishSettings | head -1)
WDUSER=$(python -c "import re,sys;print(re.search(r'userName=\"([^\"]*)\"',open('$PROFILE').read()).group(1))")
WDPWD=$(python -c "import re,sys;print(re.search(r'userPWD=\"([^\"]*)\"',open('$PROFILE').read()).group(1))")
SITE=$(python -c "import re;print(re.search(r'msdeploySite=\"([^\"]*)\"',open('$PROFILE').read()).group(1))")
URL=$(python -c "import re;print(re.search(r'publishUrl=\"([^\"]*)\"',open('$PROFILE').read()).group(1))")
MSDEPLOY="/c/Program Files/IIS/Microsoft Web Deploy V3/msdeploy.exe"

echo "==> publish (Release)"
rm -rf publish_output
dotnet publish src/Bootstrap/WarehousePlatform.Api/WarehousePlatform.Api.csproj -c Release -o publish_output >/dev/null

echo "==> inject appsettings.Production.json (SqlServer + Jwt + pilot login)"
python deploy/make-appsettings.py "$ROOT/publish_output/appsettings.Production.json"

echo "==> migrate the SQL Server DB (controlled step)"
Database__Provider=SqlServer ConnectionStrings__warehouse="$(tr -d '\r\n' < constring.txt)" \
  dotnet run --project src/Bootstrap/WarehousePlatform.Api -c Release --no-build -- migrate

echo "==> WebDeploy sync to $SITE"
PUB=$(cygpath -w "$ROOT/publish_output" 2>/dev/null || echo "$ROOT/publish_output")
"$MSDEPLOY" -verb:sync \
  -source:contentPath="$PUB" \
  -dest:contentPath="$SITE",computerName="https://$URL:8172/msdeploy.axd?site=$SITE",userName="$WDUSER",password="$WDPWD",authType="Basic" \
  -allowUntrusted -enableRule:AppOffline

echo "==> done. Verify: curl $(python -c "import re;print(re.search(r'destinationAppUrl=\"([^\"]*)\"',open('$PROFILE').read()).group(1))")api/v1/ping"
