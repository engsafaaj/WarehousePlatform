#!/usr/bin/env pwsh
# Regenerate the shared client SDK from the pinned OpenAPI contract (ADR-0014).
#
# The API is the single source of truth. When the published contract changes:
#   1. refresh clients/openapi/v1.json from a running API:
#        Invoke-WebRequest http://localhost:5080/openapi/v1.json -OutFile clients/openapi/v1.json
#   2. run this script to regenerate clients/WarehousePlatform.Sdk/Generated
#   3. build the clients solution; a compile break here IS the contract-drift signal.
#
# A breaking API change means a NEW API version (/api/v2), never a silent SDK break.
# Requires the Kiota tool:  dotnet tool install --global Microsoft.OpenApi.Kiota

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$spec = Join-Path $root 'clients/openapi/v1.json'
$out  = Join-Path $root 'clients/WarehousePlatform.Sdk/Generated'

kiota generate `
  --language CSharp `
  --openapi $spec `
  --class-name WarehouseApiClient `
  --namespace-name WarehousePlatform.Sdk `
  --output $out `
  --clean-output `
  --clear-cache `
  --log-level Error

Write-Host "SDK regenerated into $out" -ForegroundColor Green
