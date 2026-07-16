#!/usr/bin/env python3
"""Generate appsettings.Production.json for the live pilot from the gitignored secret files.
Reads constring.txt (SQL Server connection string) and deploy/pilot-secrets.env; writes the target
path given as argv[1]. Contains NO secrets itself. Used by deploy/webdeploy.sh (ADR-0015/0016)."""
import sys, json, os

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
target = sys.argv[1] if len(sys.argv) > 1 else os.path.join(root, "publish_output", "appsettings.Production.json")

conn = open(os.path.join(root, "constring.txt"), encoding="utf-8").read().strip()
env = {}
with open(os.path.join(root, "deploy", "pilot-secrets.env"), encoding="utf-8", errors="replace") as f:
    for line in f:
        line = line.strip()
        if line and not line.startswith("#") and "=" in line:
            k, v = line.split("=", 1)
            env[k.strip()] = v.strip()

cfg = {
    "Database": {"Provider": "SqlServer"},
    "ConnectionStrings": {"warehouse": conn},
    "Jwt": {
        "SigningKey": env["WAREHOUSE_JWT_SIGNING_KEY"],
        "Issuer": env["WAREHOUSE_JWT_ISSUER"],
        "Audience": env["WAREHOUSE_JWT_AUDIENCE"],
    },
    "Auth": {"Pilot": {
        "Username": env["PILOT_USERNAME"],
        "Password": env["PILOT_PASSWORD"],
        "OrganizationId": env["PILOT_ORG_ID"],
    }},
    "Logging": {"LogLevel": {"Default": "Warning", "Microsoft.AspNetCore": "Warning"}},
    "AllowedHosts": "*",
}
os.makedirs(os.path.dirname(target), exist_ok=True)
open(target, "w", encoding="utf-8").write(json.dumps(cfg, indent=2))
print("wrote", target, "(provider=SqlServer, pilot login enabled)")
