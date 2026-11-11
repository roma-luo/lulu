# Lulu overnight run.
# Starts Claude Code again and again (a fresh session each round) until Docs/PROGRESS.md begins with ROUND_DONE.
# Permissions come from .claude/settings.json, passed with --settings so they apply even before the folder is trusted.
# Only the commands listed there run; anything else is refused, never asked.
# Usage: double-click Tools\cli\run_overnight.bat. Close the window to stop at any time.
param([int]$MaxRounds = 30)

$ErrorActionPreference = "Continue"
$repo = Resolve-Path (Join-Path $PSScriptRoot "..\..")
Set-Location $repo
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new()
$OutputEncoding = [System.Text.UTF8Encoding]::new()

New-Item -ItemType Directory -Force -Path "Logs\cli" | Out-Null
$log = "Logs\cli\overnight_{0}.log" -f (Get-Date -Format "yyyyMMdd_HHmm")
function Say($m) { $line = "[{0}] {1}" -f (Get-Date -Format "HH:mm:ss"), $m; Write-Host $line; Add-Content -Path $log -Value $line -Encoding UTF8 }

# Keep the PC awake while this window is open. No power settings are changed.
Add-Type -Namespace Win32 -Name Power -MemberDefinition '[DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f);'
[Win32.Power]::SetThreadExecutionState(0x80000001) | Out-Null

# Fresh copies of the narrative and the plan, so Claude reads the current versions from inside the repo.
New-Item -ItemType Directory -Force -Path "Docs\source" | Out-Null
Copy-Item "..\..\00_admin\Lulu_Final_Narrative.md" "Docs\source\" -Force
Copy-Item "..\..\00_admin\Lulu_Final_Project_Plan_v4.md" "Docs\source\" -Force

# Work on cli/build: continue it if it exists, otherwise start it from the latest main.
git fetch origin 2>&1 | Out-Null
if (git ls-remote --heads origin cli/build) { git checkout cli/build 2>&1 | Out-Null; git pull origin cli/build 2>&1 | Out-Null }
else { git checkout main 2>&1 | Out-Null; git pull origin main 2>&1 | Out-Null; git checkout -B cli/build 2>&1 | Out-Null }
Say ("branch: " + (git rev-parse --abbrev-ref HEAD))

for ($i = 1; $i -le $MaxRounds; $i++) {
    if ((Test-Path "Docs\PROGRESS.md") -and ((Get-Content "Docs\PROGRESS.md" -TotalCount 1 -Encoding UTF8) -match "ROUND_DONE")) {
        Say "PROGRESS.md says ROUND_DONE. Stopping."
        break
    }
    $promptFile = if (Test-Path "Docs\PROGRESS.md") { "Tools\cli\resume.md" } else { "Tools\cli\kickoff.md" }
    Say "round $i with $promptFile"
    Get-Content $promptFile -Raw -Encoding UTF8 | claude -p --permission-mode acceptEdits --settings .claude/settings.json --output-format text *>> $log
    Say "round $i ended (exit $LASTEXITCODE)"
    Start-Sleep -Seconds 20
}

[Win32.Power]::SetThreadExecutionState(0x80000000) | Out-Null
Say "Finished. Read Docs\MORNING.md."
