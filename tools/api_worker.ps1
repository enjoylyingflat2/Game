# 用 Claude API 額度跑一個工作（不動用 Max 訂閱額度）。金鑰由 set_api_key.bat 加密存放。
# 用法：powershell -ExecutionPolicy Bypass -File tools\api_worker.ps1 -Task "要做的事" -Budget 3
param(
    [Parameter(Mandatory = $true)][string]$Task,
    [double]$Budget = 2,
    [string]$Model = "claude-opus-5-5",
    [string]$Tools = "Read,Grep,Glob"
)
$file = Join-Path $env:USERPROFILE ".voyage\api_key.txt"
if (-not (Test-Path $file)) { Write-Host "還沒設定金鑰，請先執行 set_api_key.bat"; exit 1 }
$sec = Get-Content $file | ConvertTo-SecureString
$root = Split-Path -Parent $PSScriptRoot
$old = $env:ANTHROPIC_API_KEY
$utf8 = New-Object System.Text.UTF8Encoding $false
try {
    $env:ANTHROPIC_API_KEY = (New-Object System.Net.NetworkCredential("", $sec)).Password
    [Console]::OutputEncoding = $utf8
    $OutputEncoding = $utf8
    Push-Location $root
    $Task | & claude -p --bare --model $Model --max-budget-usd $Budget --tools $Tools --allowedTools $Tools
    $code = $LASTEXITCODE
}
finally {
    Pop-Location
    $env:ANTHROPIC_API_KEY = $old
}
exit $code
