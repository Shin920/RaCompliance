# Developer helper for RaCompliance.Web
#   build : build only                      -> logs\build.log
#   run   : build -> DB check (read only) -> run  -> logs\build.log, logs\db.log
#   db    : build -> show SQL -> confirm -> apply to the database
# "run" never changes the database. Use "db" after reviewing logs\migration.sql.
param([ValidateSet("build", "run", "db")][string]$Mode = "run")

$ErrorActionPreference = "Continue"
$proj = Split-Path $PSScriptRoot -Parent
Set-Location $proj
$logDir = Join-Path $proj "logs"
New-Item -ItemType Directory -Force $logDir | Out-Null
$env:PATH += ";$env:USERPROFILE\.dotnet\tools"
$env:DOTNET_CLI_UI_LANGUAGE = "en"
$url = "http://localhost:5005"

function Step([string]$title, [string]$logName, [scriptblock]$cmd, [switch]$Quiet) {
    Write-Host ""
    Write-Host "==> $title" -ForegroundColor Cyan
    $out = & $cmd 2>&1 | ForEach-Object { "$_" }
    $code = $LASTEXITCODE
    $out | Out-File (Join-Path $logDir $logName) -Encoding utf8 -Append
    if (-not $Quiet) { $out | ForEach-Object { Write-Host $_ } }
    $script:lastOutput = $out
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

# 2. DB check (read only)
$modelChanged = (Step "Check model changes" "db.log" { dotnet ef migrations has-pending-model-changes --no-build } -Quiet) -ne 0
$listCode = Step "Check database" "db.log" { dotnet ef migrations list --no-build } -Quiet
$notApplied = @($script:lastOutput | Where-Object { $_ -match '\(Pending\)' })

if ($Mode -eq "db") {
    if ($modelChanged) { Fail "Model has changes without a migration (dotnet ef migrations add <Name>)" "db.log" }
    if ($listCode -ne 0) { Fail "Check database" "db.log" }
    if ($notApplied.Count -eq 0) { Write-Host "Database is up to date." -ForegroundColor Green; Read-Host "Press Enter to close"; exit 0 }

    $code = Step "Create SQL script" "db.log" { dotnet ef migrations script --idempotent --no-build -o (Join-Path $logDir "migration.sql") } -Quiet
    if ($code -ne 0) { Fail "Create SQL script" "db.log" }
    Write-Host "Not applied yet:" -ForegroundColor Yellow
    $notApplied | ForEach-Object { Write-Host "  $_" }
    Write-Host "Review the SQL first: logs\migration.sql" -ForegroundColor Yellow
    if ((Read-Host "Type YES to apply to the database") -cne "YES") { Write-Host "Cancelled. Nothing was changed."; exit 0 }

    $code = Step "Update database" "db.log" { dotnet ef database update --no-build }
    if ($code -ne 0) { Fail "Update database" "db.log" }
    Read-Host "Done. Press Enter to close"
    exit 0
}

if ($modelChanged) { Write-Host "WARNING: could not confirm that the model matches the migrations. See logs\db.log" -ForegroundColor Yellow }
if ($listCode -ne 0) { Write-Host "WARNING: could not check the database. See logs\db.log" -ForegroundColor Yellow }
if ($notApplied.Count -gt 0) {
    Write-Host "WARNING: database changes are not applied yet:" -ForegroundColor Yellow
    $notApplied | ForEach-Object { Write-Host "  $_" -ForegroundColor Yellow }
    Write-Host "To review and apply: powershell -ExecutionPolicy Bypass -File scripts\dev.ps1 -Mode db" -ForegroundColor Yellow
}
# 3. Run (opens the browser a few seconds later)
Write-Host ""
Write-Host "Starting site: $url   (stop with Ctrl+C)" -ForegroundColor Green
Start-Process powershell -WindowStyle Hidden -ArgumentList "-NoProfile -Command Start-Sleep 6; Start-Process '$url'"
dotnet run --no-build --launch-profile http
