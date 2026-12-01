# Creates local secrets for the compose stack (Windows). Safe to re-run: existing files are kept.
$ErrorActionPreference = 'Stop'
$deploy = Join-Path $PSScriptRoot '..\deploy'
$secrets = Join-Path $deploy 'secrets'
New-Item -ItemType Directory -Force -Path $secrets | Out-Null

function New-RandomString([int]$Length = 32) {
    $chars = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789'.ToCharArray()
    $bytes = [System.Security.Cryptography.RandomNumberGenerator]::GetBytes($Length)
    -join ($bytes | ForEach-Object { $chars[$_ % $chars.Length] })
}

function Write-Utf8NoBom([string]$Path, [string]$Content) {
    [System.IO.File]::WriteAllText($Path, $Content, (New-Object System.Text.UTF8Encoding $false))
}

$dbPassword = Join-Path $secrets 'db_password'
if (-not (Test-Path $dbPassword)) {
    Write-Utf8NoBom $dbPassword (New-RandomString 32)
    Write-Host 'created deploy/secrets/db_password'
}

$cachePassword = Join-Path $secrets 'cache_password'
if (-not (Test-Path $cachePassword)) {
    Write-Utf8NoBom $cachePassword (New-RandomString 32)
    Write-Host 'created deploy/secrets/cache_password'
}

$s3 = Join-Path $secrets 'seaweedfs_s3.json'
if (-not (Test-Path $s3)) {
    $json = @{
        identities = @(@{
            name        = 'cone'
            credentials = @(@{ accessKey = (New-RandomString 20); secretKey = (New-RandomString 40) })
            actions     = @('Admin', 'Read', 'Write', 'List', 'Tagging')
        })
    } | ConvertTo-Json -Depth 5
    Write-Utf8NoBom $s3 $json
    Write-Host 'created deploy/secrets/seaweedfs_s3.json'
}

$envFile = Join-Path $deploy '.env'
if (-not (Test-Path $envFile)) {
    $content = (Get-Content (Join-Path $deploy '.env.example') -Raw) `
        -replace '(?m)^KEYCLOAK_ADMIN_PASSWORD=.*$', "KEYCLOAK_ADMIN_PASSWORD=$(New-RandomString 24)" `
        -replace '(?m)^KEYCLOAK_DB_PASSWORD=.*$', "KEYCLOAK_DB_PASSWORD=$(New-RandomString 24)" `
        -replace '(?m)^MEILI_MASTER_KEY=.*$', "MEILI_MASTER_KEY=$(New-RandomString 32)" `
        -replace '(?m)^CONE_WEB_CLIENT_SECRET=.*$', "CONE_WEB_CLIENT_SECRET=$(New-RandomString 40)" `
        -replace '(?m)^CONE_API_ADMIN_CLIENT_SECRET=.*$', "CONE_API_ADMIN_CLIENT_SECRET=$(New-RandomString 40)"
    Write-Utf8NoBom $envFile $content
    Write-Host 'created deploy/.env'
}
elseif (-not (Select-String -Path $envFile -Pattern '^CONE_API_ADMIN_CLIENT_SECRET=' -Quiet)) {
    # Added in CT-013: give an existing .env the new secret (see deploy/keycloak/README.md for the existing realm).
    $existing = Get-Content $envFile -Raw
    Write-Utf8NoBom $envFile ($existing.TrimEnd() + "`nCONE_API_ADMIN_CLIENT_SECRET=$(New-RandomString 40)`n")
    Write-Host 'added CONE_API_ADMIN_CLIENT_SECRET to deploy/.env'
}
