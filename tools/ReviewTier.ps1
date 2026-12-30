$RiskWords = 'auth(?!or(?!i[sz]))|jwt|otp|password|token|secret|role|rbac|permission|security|member|delete|remove|attachment|upload|migration|dbcontext|unitofwork|repository|hub|middleware'
$RiskPaths = @(
    '(^|/)Program\.cs$',
    '(^|/)DependencyInjection\.cs$',
    '(^|/)appsettings[^/]*\.json$',
    '(^|/)(Dockerfile|docker-compose[^/]*\.yml)$',
    '\.sql$',
    '/Domain/|\.Domain/',
    '/Features/Users/',
    '(^|/)UsersController\.cs$',
    'Settings\.cs$',
    '^(tools|\.githooks|\.github)/'
)
$TestPaths = '(^|/)[^/]*Tests/|\.(test|spec)\.[jt]sx?$'

function Test-RiskFile([string] $File) {
    if ($File -match $TestPaths -or $File -match '\.(md|scss|css|svg|png|jpg)$') { return $false }
    foreach ($pattern in $RiskPaths) { if ($File -match $pattern) { return $true } }
    return ($File -replace '^(backend/)?EnterpriseProjectManagement\.[^/]+/', '') -match $RiskWords
}

function Get-ReviewTier([string[]] $Files) {
    $named = @($Files | Where-Object { $_ })
    if ($named.Count -eq 0) { return 'Risk' }
    if (@($named | Where-Object { Test-RiskFile $_ }).Count -gt 0) { return 'Risk' }
    if (@($named | Where-Object { $_ -notmatch '\.md$' }).Count -eq 0) { return 'Docs' }
    return 'Standard'
}

function Get-RequiredRounds([string] $Tier) {
    if ($Tier -eq 'Risk') { return @('R1', 'R2', 'Confirm', 'code-review') }
    return @('R1', 'R2')
}
