#!/usr/bin/env pwsh
[CmdletBinding()]
param(
    [ValidateSet('prepare', 'stamp', 'verify')]
    [string] $Action = 'prepare',
    [string] $Base = 'origin/dev',
    [string] $Rounds = '',
    [string] $Risk = '',
    [string] $PrText = '',
    [string] $RepoRoot
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

if (-not $RepoRoot) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
}

if ($PrText) { $PrText = (Resolve-Path -LiteralPath $PrText).Path }
. (Join-Path $PSScriptRoot 'ReviewTier.ps1')
$gitDir = (& git -C $RepoRoot rev-parse --absolute-git-dir).Trim()
$scratchDir = Join-Path $gitDir 'review-scratch'
$stampFile = Join-Path $gitDir 'review-stamp.json'
$riskFile = Join-Path $gitDir 'review-risk.json'
$reviewedHeadFile = Join-Path $scratchDir 'head.txt'
$openFindingsFile = Join-Path $scratchDir 'open-findings.json'
$headSha = (& git -C $RepoRoot rev-parse HEAD).Trim()

function Get-ChangedFiles([string] $BaseRef) {
    $mergeBase = (& git -C $RepoRoot merge-base $BaseRef HEAD 2>$null)
    if ($LASTEXITCODE -ne 0 -or -not $mergeBase) {
        $mergeBase = (& git -C $RepoRoot rev-parse HEAD~1 2>$null)
    }
    if (-not $mergeBase -or $mergeBase.Trim() -eq $headSha) {
        $mergeBase = (& git -C $RepoRoot rev-parse HEAD~1 2>$null)
    }
    $mergeBase = $mergeBase.Trim()
    $files = @(& git -C $RepoRoot diff --name-only --no-renames "$mergeBase...HEAD" | Where-Object { $_ -ne '' })
    return [pscustomobject]@{
        MergeBase = $mergeBase
        Files     = $files
        Tier      = Get-ReviewTier $files
    }
}

function Test-DeclaredRisk {
    if (-not (Test-Path $riskFile)) { return $false }
    $declared = Get-Content -Raw -Path $riskFile | ConvertFrom-Json
    return $declared.branch -eq "$(& git -C $RepoRoot branch --show-current)".Trim()
}

function Assert-CleanIdentity {
    & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Test-CommitIdentity.ps1') -RepoRoot $RepoRoot -Base $Base
    if ($LASTEXITCODE -ne 0) { exit 1 }
}

function Assert-CleanTree {
    $dirty = @(& git -C $RepoRoot status --porcelain --untracked-files=no)
    $dirty += @(& git -C $RepoRoot ls-files --others --exclude-standard -- backend frontend tools .githooks | ForEach-Object { "?? $_" })
    if ($dirty.Count -gt 0) {
        $dirty | ForEach-Object { Write-Host $_ }
        Write-Host 'Commit or move these files first: the review covers HEAD only.' -ForegroundColor Red
        exit 1
    }
}

if ($Action -eq 'prepare') {
    Assert-CleanTree
    Assert-CleanIdentity
    if ($PrText) {
        & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Test-CommitIdentity.ps1') -MessageFile $PrText
        if ($LASTEXITCODE -ne 0) { exit 1 }
    }
    if ($Risk) {
        $declared = @{ branch = "$(& git -C $RepoRoot branch --show-current)".Trim(); reason = $Risk }
        [System.IO.File]::WriteAllText($riskFile, ($declared | ConvertTo-Json))
    }
    Write-Host ">>> [Step 1] Running 4 Automated Gates before dispatching the review rounds..." -ForegroundColor Cyan
    & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Invoke-CodeReview.ps1') -RepoRoot $RepoRoot
    if ($LASTEXITCODE -ne 0) {
        throw "Automated gates failed. Fix gate errors before running the review rounds."
    }

    if (Test-Path $scratchDir) { Remove-Item -Recurse -Force $scratchDir }
    New-Item -ItemType Directory -Force -Path $scratchDir | Out-Null

    $diffInfo = Get-ChangedFiles $Base
    $tier = if (Test-DeclaredRisk) { 'Risk' } else { $diffInfo.Tier }
    [System.IO.File]::WriteAllText($reviewedHeadFile, $headSha)
    $diffPath = Join-Path $scratchDir 'diff.patch'
    $filesPath = Join-Path $scratchDir 'files.txt'

    $diffContent = (& git -C $RepoRoot diff --no-color --no-renames "$($diffInfo.MergeBase)...HEAD") -join "`n"
    [System.IO.File]::WriteAllText($diffPath, $diffContent, (New-Object System.Text.UTF8Encoding($false)))
    [System.IO.File]::WriteAllText($filesPath, ($diffInfo.Files -join "`n"), (New-Object System.Text.UTF8Encoding($false)))

    $header = @(
        "RepoRoot: $RepoRoot",
        "HeadSHA: $headSha",
        "Tier: $tier",
        "DiffPath: $diffPath",
        "FilesPath: $filesPath"
    )
    if ($PrText) { $header += "PrTextPath: $PrText" }
    $promptPath = Join-Path $RepoRoot '.agent/skills/code-review/reviewer-prompt.md'

    $dispatch = [ordered]@{}
    foreach ($round in (Get-RequiredRounds $tier)) {
        $roundFile = Join-Path $scratchDir "dispatch-$round.md"
        $lines = @("Round: $round") + $header + @('', "Read $promptPath and follow the shared rules and the section of this round.")
        [System.IO.File]::WriteAllText($roundFile, ($lines -join "`n"), (New-Object System.Text.UTF8Encoding($false)))
        $dispatch[$round] = $roundFile
    }

    $prepResult = [ordered]@{
        status       = 'ready'
        head         = $headSha
        mergeBase    = $diffInfo.MergeBase
        fileCount    = $diffInfo.Files.Count
        tier         = $tier
        dispatch     = $dispatch
        openFindings = $openFindingsFile
    }
    Write-Host "`n>>> [Step 2] Dispatch files generated ($tier):" -ForegroundColor Green
    Write-Host ($prepResult | ConvertTo-Json -Depth 4)
    exit 0
}

if ($Action -eq 'stamp') {
    Assert-CleanTree
    Assert-CleanIdentity
    if (-not (Test-Path $reviewedHeadFile) -or (Get-Content -Raw -Path $reviewedHeadFile).Trim() -ne $headSha) {
        Write-Host "STAMP REJECTED: prepare did not run for HEAD $headSha." -ForegroundColor Red
        exit 1
    }
    $diffInfo = Get-ChangedFiles $Base
    $tier = if (Test-DeclaredRisk) { 'Risk' } else { $diffInfo.Tier }
    $requiredRounds = Get-RequiredRounds $tier
    $providedRounds = @($Rounds.Split(',') | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ })

    $missing = @($requiredRounds | Where-Object { $providedRounds -notcontains $_.ToLowerInvariant() })
    if ($missing.Count -gt 0) {
        Write-Host "STAMP REJECTED: tier $tier is missing rounds: $($missing -join ', ')" -ForegroundColor Red
        exit 1
    }

    if (-not (Test-Path $openFindingsFile)) {
        Write-Host "STAMP REJECTED: write the open findings to $openFindingsFile ([] when there are none)." -ForegroundColor Red
        exit 1
    }
    $openFindings = @(Get-Content -Raw -Path $openFindingsFile | ConvertFrom-Json)
    $invalid = @($openFindings | Where-Object { $_.severity -notin 'Critical', 'High', 'Medium' })
    $blocking = @($openFindings | Where-Object { $_.severity -in 'Critical', 'High' })
    if ($invalid.Count -gt 0 -or $blocking.Count -gt 0) {
        $blocking | ForEach-Object { Write-Host "[$($_.severity)] $($_.title) - $($_.file)" -ForegroundColor Red }
        Write-Host "STAMP REJECTED: $($blocking.Count) open Critical/High finding(s), $($invalid.Count) with an unknown severity." -ForegroundColor Red
        exit 1
    }

    & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Invoke-CodeReview.ps1') -RepoRoot $RepoRoot
    if ($LASTEXITCODE -ne 0) {
        Write-Host "STAMP REJECTED: Automated Code Review Gates failed." -ForegroundColor Red
        exit 1
    }

    $stampData = [ordered]@{
        head         = $headSha
        rounds       = $providedRounds
        tier         = $tier
        openFindings = $openFindings.Count
        status       = 'passed'
        timestamp    = [DateTimeOffset]::UtcNow.ToString('o')
    }
    [System.IO.File]::WriteAllText($stampFile, ($stampData | ConvertTo-Json -Depth 3), (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "STAMP CREATED FOR HEAD $headSha (tier=$tier; rounds=$($providedRounds -join ','))" -ForegroundColor Green
    exit 0
}

if ($Action -eq 'verify') {
    Write-Host "=== [Pre-Push Gate] Verifying Review Stamp for HEAD $headSha ===" -ForegroundColor Cyan
    Assert-CleanIdentity
    if (-not (Test-Path $stampFile)) {
        Write-Host "PUSH BLOCKED: No review stamp found!" -ForegroundColor Red
        Write-Host "Run the review before pushing:" -ForegroundColor Yellow
        Write-Host "  1. pwsh -NoProfile -File tools/Invoke-PrePushReview.ps1 -Action prepare" -ForegroundColor Yellow
        Write-Host "  2. Run every round that prepare lists" -ForegroundColor Yellow
        Write-Host "  3. pwsh -NoProfile -File tools/Invoke-PrePushReview.ps1 -Action stamp -Rounds '<rounds>'" -ForegroundColor Yellow
        exit 1
    }

    $stamp = Get-Content -Raw -Path $stampFile | ConvertFrom-Json
    if ($stamp.head -ne $headSha) {
        Write-Host "PUSH BLOCKED: Review stamp is stale (stamped for $($stamp.head), but current HEAD is $headSha)!" -ForegroundColor Red
        Write-Host "Review the new commit and stamp again." -ForegroundColor Yellow
        exit 1
    }

    $diffInfo = Get-ChangedFiles $Base
    $tier = if ($stamp.tier -eq 'Risk') { 'Risk' } else { $diffInfo.Tier }
    $requiredRounds = Get-RequiredRounds $tier
    $stampedRounds = @($stamp.rounds | ForEach-Object { $_.ToString().ToLowerInvariant() })
    $missing = @($requiredRounds | Where-Object { $stampedRounds -notcontains $_.ToLowerInvariant() })

    if ($missing.Count -gt 0 -or $stamp.status -ne 'passed') {
        Write-Host "PUSH BLOCKED: Stamp is missing required rounds ($($missing -join ', ')) or status is not 'passed'." -ForegroundColor Red
        exit 1
    }

    Write-Host "OK: Valid review stamp verified for HEAD $headSha (rounds: $($stampedRounds -join ', '))." -ForegroundColor Green
    & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Invoke-CodeReview.ps1') -RepoRoot $RepoRoot
    exit $LASTEXITCODE
}
