# Developer helper for RaCompliance.Web
#   build : build only                      -> logs\build.log
#   run   : build -> DB migration -> run     -> logs\build.log, logs\db.log
param([ValidateSet("build", "run")][string]$Mode = "run")

$ErrorActionPreference = "Continue"
$proj = Split-Path $PSScriptRoot -Parent
Set-Location $proj
$logDir = Join-Path $proj "logs"
New-Item -ItemType Directory -Force $logDir | Out-Null
$env:PATH += ";$env:USERPROFILE\.dotnet\tools"
$env:DOTNET_CLI_UI_LANGUAGE = "en"
$url = "http://localhost:5005"

function Step([string]$title, [string]$logName, [scriptblock]$cmd) {
    Write-Host ""
    Write-Host "==> $title" -ForegroundColor Cyan
    $out = & $cmd 2>&1 | ForEach-Object { "$_" }
    $code = $LASTEXITCODE
    $out | Out-File (Join-Path $logDir $logName) -Encoding utf8 -Append
    $out | ForEach-Object { Write-Host $_ }
    return $code
}

function Fail([string]$what, [string]$logName) {
    Write-Host ""
    Write-Host "FAILED: $what" -ForegroundColor Red
    Write-Host "Log: logs\$logName  (tell Claude to read it)" -ForegroundColor Yellow
    Read-Host "Press Enter to close"
    exit 1
}

# start fresh logs
Remove-Item (Join-Path $logDir "build.log"), (Join-Path $logDir "db.log") -ErrorAction SilentlyContinue
"[$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')] mode=$Mode" | Out-File (Join-Path $logDir "build.log") -Encoding utf8

# 0. Stop a previously started copy of this site (it locks the .exe)
$running = Get-Process -Name "RaCompliance.Web" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "Stopping running site (PID $($running.Id -join ', '))" -ForegroundColor Yellow
    $running | Stop-Process -Force
    Start-Sleep -Seconds 1
}

# 1. Build
$code = Step "Build" "build.log" { dotnet build --nologo -v q }
if ($code -ne 0) { Fail "Build" "build.log" }
Write-Host "Build OK" -ForegroundColor Green
if ($Mode -eq "build") { Read-Host "Press Enter to close"; exit 0 }

# 2. DB migration (auto-create when the model changed)
$pending = Step "Check model changes" "db.log" { dotnet ef migrations has-pending-model-changes --no-build }
if ($pending -ne 0) {
    $name = "Auto_" + (Get-Date -Format "yyyyMMddHHmm")
    $code = Step "Add migration $name" "db.log" { dotnet ef migrations add $name }
    if ($code -ne 0) { Fail "Add migration" "db.log" }
}
$code = Step "Update database" "db.log" { dotnet ef database update }
if ($code -ne 0) { Fail "Update database" "db.log" }

# 3. Run (opens the browser a few seconds later)
Write-Host ""
Write-Host "Starting site: $url   (stop with Ctrl+C)" -ForegroundColor Green
Start-Process powershell -WindowStyle Hidden -ArgumentList "-NoProfile -Command Start-Sleep 6; Start-Process '$url'"
dotnet run --no-build --launch-profile http
