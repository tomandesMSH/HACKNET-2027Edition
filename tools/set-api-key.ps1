# Saves your API key (OpenRouter by default) into the HACKNET-2027Edition mod's config file,
# checks that the key works, and offers to start Hacknet.
# The key is typed into this window only; it is not printed or sent anywhere except the AI service.
#
# Usage:  powershell -ExecutionPolicy Bypass -File tools\set-api-key.ps1 [-HacknetDir "D:\...\Hacknet"]
param(
    [string]$HacknetDir = "C:\Program Files (x86)\Steam\steamapps\common\Hacknet"
)

$ErrorActionPreference = "Stop"
$cfg = Join-Path $HacknetDir "BepInEx\config\hacknet-2027edition.cfg"

Write-Host ""
Write-Host "=== HACKNET-2027Edition: API key setup ===" -ForegroundColor Cyan
if (-not (Test-Path $cfg)) {
    Write-Host "Config not found: $cfg" -ForegroundColor Red
    Write-Host "Start Hacknet once with the mod installed (it creates the file), then run this again."
    Read-Host "Press Enter to close"
    exit 1
}

Write-Host "Get a free key at https://openrouter.ai/keys (sign in, then Create Key), and paste it here."
Write-Host "(Nothing appears while you paste; that's normal. Right-click pastes in this window.)"
$secure = Read-Host "API key" -AsSecureString
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
try { $key = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr).Trim() }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }

if ($key.Length -eq 0) {
    Write-Host "No key entered. Nothing was saved." -ForegroundColor Red
    Read-Host "Press Enter to close"
    exit 1
}

$baseUrl = (Select-String -Path $cfg -Pattern '^\s*BaseUrl\s*=\s*(.+)$' | Select-Object -First 1).Matches.Groups[1].Value.Trim()
if ($baseUrl -match "openrouter\.ai") {
    # Free check: OpenRouter's key endpoint costs nothing.
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    try {
        Invoke-RestMethod -Uri "https://openrouter.ai/api/v1/key" -Headers @{ Authorization = "Bearer $key" } | Out-Null
        Write-Host "Key works." -ForegroundColor Green
    } catch {
        $code = $_.Exception.Response.StatusCode.value__
        if ($code -eq 401) {
            Write-Host "OpenRouter rejected this key. Nothing was saved." -ForegroundColor Red
            Read-Host "Press Enter to close"
            exit 1
        }
        Write-Host "Couldn't verify the key right now ($($_.Exception.Message)). Saving it anyway." -ForegroundColor Yellow
    }
}

$lines = Get-Content $cfg
$lines = $lines | ForEach-Object { if ($_ -match '^\s*ApiKey\s*=') { "ApiKey = $key" } else { $_ } }
Set-Content -Path $cfg -Value $lines -Encoding UTF8
$key = $null
Write-Host "Saved to $cfg" -ForegroundColor Green
Write-Host "Keep that file private: never share or upload it."
Write-Host ""

$answer = Read-Host "Start Hacknet now? (y/n)"
if ($answer -match '^[yY]') {
    Start-Process "steam://rungameid/365450"
    Write-Host "Starting Hacknet. In the game, type:  ai help"
}
Start-Sleep -Seconds 3
