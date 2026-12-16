# RaCompliance.Web sample setup
# Creates an ASP.NET Core Razor Pages project, connects it to the server test DB,
# creates the Materials table and starts the site.

param(
    [string]$ProjectDir = "C:\dev\RaCompliance.Web",
    [string]$DbServer   = "172.16.50.53,1433",
    [string]$Database   = "RaCompliance_Test",
    [string]$DbUser     = "ra_dev"
)

$ErrorActionPreference = "Continue"   # native command failures are checked via exit code
$overlay = Join-Path $PSScriptRoot "overlay"

function Run([string]$title, [scriptblock]$cmd) {
    Write-Host ""
    Write-Host "==> $title" -ForegroundColor Cyan
    & $cmd
    if ($LASTEXITCODE -ne 0) {
        Write-Host "FAILED: $title (exit code $LASTEXITCODE)" -ForegroundColor Red
        Read-Host "Press Enter to close"
        exit 1
    }
}

# 1. Check tools
Run ".NET SDK version" { dotnet --version }
# dotnet-ef must match the project's .NET 10 (latest 11.x needs .NET 11)
dotnet tool uninstall --global dotnet-ef *> $null
Run "Install dotnet-ef 10.x" { dotnet tool install --global dotnet-ef --version "10.*" }
$env:PATH += ";$env:USERPROFILE\.dotnet\tools"

# 2. Create project (stop if the folder already exists)
if (Test-Path (Join-Path $ProjectDir "RaCompliance.Web.csproj")) {
    Write-Host ""
    Write-Host "Project already exists, continuing: $ProjectDir" -ForegroundColor Yellow
} else {
    Run "Create Razor Pages project" { dotnet new webapp -n RaCompliance.Web -o $ProjectDir }
}

# 3. Copy sample source files over the template
Write-Host ""
Write-Host "==> Copy sample files" -ForegroundColor Cyan
Copy-Item -Path (Join-Path $overlay "*") -Destination $ProjectDir -Recurse -Force -ErrorAction Stop

Push-Location $ProjectDir
try {
    # 4. Packages
    Run "Add EF Core SqlServer" { dotnet add package Microsoft.EntityFrameworkCore.SqlServer --version "10.*" }
    Run "Add EF Core Design"    { dotnet add package Microsoft.EntityFrameworkCore.Design --version "10.*" }

    # 5. Connection string in user-secrets (password is not stored in the project)
    Run "Init user-secrets" { dotnet user-secrets init }
    $secure = Read-Host "Enter password for $DbUser" -AsSecureString
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    $pw = [Runtime.InteropServices.Marshal]::PtrToStringAuto($bstr)
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
    $conn = "Server=$DbServer;Database=$Database;User Id=$DbUser;Password=$pw;TrustServerCertificate=True"
    Run "Save connection string" { dotnet user-secrets set "ConnectionStrings:Default" $conn }
    $pw = $null; $conn = $null

    # 6. Create table on the server test DB
    if (-not (Test-Path "Migrations")) { Run "Create migration" { dotnet ef migrations add Init } }
    Run "Apply to database" { dotnet ef database update }

    # 7. Run
    Write-Host ""
    Write-Host "Setup done. Starting the site..." -ForegroundColor Green
    Write-Host "Open the http://localhost:xxxx address shown below and add /Materials" -ForegroundColor Green
    Write-Host "Stop with Ctrl+C" -ForegroundColor Green
    dotnet run
}
finally {
    Pop-Location
}
