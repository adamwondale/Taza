param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^P\d{2}$')]
    [string]$Phase
)

$ErrorActionPreference = 'Stop'

function Invoke-GateStep {
    param([string]$Executable, [string[]]$CommandArguments)

    & $Executable @CommandArguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Executable $($CommandArguments -join ' ') failed with exit code $LASTEXITCODE."
    }
}

$npmCommand = if ($env:OS -eq 'Windows_NT') { 'npm.cmd' } else { 'npm' }
Push-Location (Join-Path $PSScriptRoot '..')
try {
    Invoke-GateStep dotnet @('build', 'backend/Taza.sln')
    Invoke-GateStep dotnet @('format', 'backend/Taza.sln', '--verify-no-changes')
    Invoke-GateStep dotnet @('test', 'backend/Taza.sln', '--no-build', '--filter', "Phase=$Phase")
    Invoke-GateStep $npmCommand @('--prefix', 'frontend', 'run', 'lint')
    Invoke-GateStep $npmCommand @('--prefix', 'frontend', 'run', 'typecheck')
    Invoke-GateStep $npmCommand @('--prefix', 'frontend', 'run', 'test:unit')
    Invoke-GateStep docker @('compose', '-f', 'docker-compose.test.yml', 'up', '-d', '--build', '--wait', '--wait-timeout', '120')
    Invoke-GateStep $npmCommand @('--prefix', 'frontend', 'run', 'test:e2e', '--', '--grep', "@$Phase\b")
    Invoke-GateStep dotnet @('test', 'backend/Taza.sln', '--no-build')
    Invoke-GateStep $npmCommand @('--prefix', 'frontend', 'run', 'test:e2e')
} finally {
    Pop-Location
}
