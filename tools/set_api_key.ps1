# 輸入 Claude API 金鑰（畫面不會顯示），用 Windows 帳號加密存在自己的使用者資料夾，然後測一次。
$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$dir = Join-Path $env:USERPROFILE ".voyage"
New-Item -ItemType Directory -Force $dir | Out-Null
Write-Host "請貼上 API 金鑰（sk-ant- 開頭，按滑鼠右鍵貼上，畫面只會顯示星號），再按 Enter："
$s = Read-Host -AsSecureString
if ($s.Length -lt 20) { Write-Host "太短了，沒有存。" ; exit 1 }
$s | ConvertFrom-SecureString | Set-Content (Join-Path $dir "api_key.txt") -Encoding ASCII
Write-Host "已加密存好，測試中（花費不到 0.01 美元）..."
& (Join-Path $PSScriptRoot "api_worker.ps1") -Task "只回答兩個字：成功" -Model "claude-haiku-5-5" -Budget 0.05
if ($LASTEXITCODE -eq 0) { Write-Host "API 可以用了。" } else { Write-Host "測試沒過，把上面的訊息給 Claude 看（不要貼金鑰）。" }
