#!/usr/bin/env pwsh
[CmdletBinding()]
param(
    [string] $MessageFile,
    [string] $Base = 'origin/dev',
    [string] $RepoRoot = (Join-Path $PSScriptRoot '..')
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$trailerPattern = '(?im)^\s*(co-authored-by|signed-off-by|assisted-by|generated-by)\s*:.*$|^\W*generated (with|by)\b.*$'
$problems = New-Object System.Collections.Generic.List[string]

function Add-TrailerProblems([string] $Text, [string] $Label) {
    foreach ($match in [regex]::Matches($Text, $trailerPattern)) {
        $problems.Add("${Label}: $($match.Value.Trim())")
    }
}

if ($MessageFile) {
    Add-TrailerProblems ([System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $MessageFile).Path)) 'commit message'
} else {
    $owner = "$(& git -C $RepoRoot config user.email)".Trim()
    if (-not $owner) { throw 'git config user.email is empty.' }
    $commits = @(& git -C $RepoRoot rev-list --no-merges "$Base..HEAD")
    if ($LASTEXITCODE -ne 0) { throw "Cannot list commits of $Base..HEAD." }
    foreach ($commit in $commits) {
        $short = $commit.Substring(0, 8)
        $author, $committer = (& git -C $RepoRoot show -s --format='%ae%n%ce' $commit)
        if ($author -ne $owner) { $problems.Add("${short}: author is $author, expected $owner") }
        if ($committer -ne $owner) { $problems.Add("${short}: committer is $committer, expected $owner") }
        Add-TrailerProblems ((& git -C $RepoRoot show -s --format='%B' $commit) -join "`n") $short
    }
}

if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host $_ -ForegroundColor Red }
    Write-Host 'Commits must carry one identity and no signature or co-author line.' -ForegroundColor Yellow
    exit 1
}
Write-Host 'OK: commit identity is clean.' -ForegroundColor Green
exit 0
