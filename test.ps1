# Runs the Release tests before release.ps1. Does not sign or publish.
# Builds bin/obj and writes TRX evidence to ResultsDirectory. Exits nonzero on failure.
# Compatible with Windows PowerShell 5.1 and PowerShell 7.
[CmdletBinding()]
param(
    [string]$ResultsDirectory = (Join-Path $env:USERPROFILE ('scratch\killersetup-tests\retained\' + [Guid]::NewGuid().ToString('N')))
)

$ErrorActionPreference = 'Stop'

# These files never need the tests again. Anything a test reads must stay out of this list. PersonalPathTests.cs is the one
# exception: it reads every tracked file, so after editing one of these, run that test alone.
$docs = '^(README|CONTRIBUTING|CHANGELOG)\.md$'
. (Join-Path $PSScriptRoot 'build\docs-only-tests.ps1')
$pass = Start-TestPass $PSScriptRoot $docs -Full:$PSBoundParameters.ContainsKey('ResultsDirectory')
if ($pass.Kept) { exit 0 }

Push-Location $PSScriptRoot
try {
    $ResultsDirectory = [IO.Path]::GetFullPath($ResultsDirectory)
    New-Item -ItemType Directory -Path $ResultsDirectory -Force | Out-Null
    # The Windows program's tests on .NET Framework, then the Linux program's on modern .NET, which need no Linux. One
    # results file each, because two projects run together would overwrite the same one.
    $suites = [ordered]@{
        'tests.trx'       = 'tests\KillerSetup.Tests\KillerSetup.Tests.csproj'
        'linux-tests.trx' = 'tests\KillerSetup.Linux.Tests\KillerSetup.Linux.Tests.csproj'
    }
    foreach ($name in $suites.Keys) {
        if (Test-Path -LiteralPath (Join-Path $ResultsDirectory $name)) {
            throw "ResultsDirectory already contains $name. Choose a new results directory."
        }
    }

    # The tests compile the code without the window, so the program itself is built too.
    Write-Host 'Building KillerSetup.csproj (Release)' -ForegroundColor Cyan
    dotnet build KillerSetup.csproj -c Release --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "The Release build failed (exit $LASTEXITCODE)." }

    foreach ($name in $suites.Keys) {
        $project = $suites[$name]
        $resultFile = Join-Path $ResultsDirectory $name
        Write-Host "Running Release tests: $project" -ForegroundColor Cyan
        dotnet test $project -c Release --nologo --logger "trx;LogFileName=$name" --results-directory $ResultsDirectory
        if ($LASTEXITCODE -ne 0) { throw "Release tests failed in $project (exit $LASTEXITCODE)." }
        if (-not (Test-Path -LiteralPath $resultFile)) { throw "$project produced no TRX results." }
        [xml]$results = Get-Content -LiteralPath $resultFile -Raw
        $counters = $results.TestRun.ResultSummary.Counters
        if (-not $counters -or [int]$counters.executed -le 0 -or [int]$counters.failed -ne 0 -or
            $results.TestRun.ResultSummary.outcome -ne 'Completed') {
            throw "$project did not complete successfully with executed tests."
        }
    }
    Save-TestPass $pass
    Write-Host "Tests passed. Results: $ResultsDirectory" -ForegroundColor Green
    Write-Host 'The Linux program and its packages are built and checked by build\package-linux.ps1, which release.ps1 runs.'
    exit 0
}
catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
finally {
    Pop-Location
}
