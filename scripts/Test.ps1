param(
    [string] $Configuration = 'Debug',
    [string] $ResultsDirectory = 'TestResults',
    [string] $Filter = '',
    [ValidateSet('Aardvark.Embree.Tests', 'Aardvark.Embree.Diagnostics.Tests')]
    [string[]] $Project = @('Aardvark.Embree.Tests', 'Aardvark.Embree.Diagnostics.Tests')
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repository = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (![System.IO.Path]::IsPathRooted($ResultsDirectory)) {
    $ResultsDirectory = Join-Path $repository $ResultsDirectory
}
$failed = $false
foreach ($testProject in $Project) {
    $results = Join-Path $ResultsDirectory $testProject
    New-Item -ItemType Directory -Force -Path $results | Out-Null
    $trxPath = Join-Path $results 'tests.trx'
    if (Test-Path -LiteralPath $trxPath) { Remove-Item -LiteralPath $trxPath }
    if ($testProject -eq 'Aardvark.Embree.Tests') {
        foreach ($oldReport in (Get-ChildItem -LiteralPath $results -Filter 'coverage.cobertura.xml' -Recurse)) {
            Remove-Item -LiteralPath $oldReport.FullName
        }
    }
    $arguments = @('test', (Join-Path $repository "src/$testProject/$testProject.csproj"),
        '--no-build', '--configuration', $Configuration,
        '--results-directory', $results, '--logger', 'trx;LogFileName=tests.trx',
        '--logger', 'console;verbosity=normal')
    if ($Filter) { $arguments += @('--filter', $Filter) }
    if ($testProject -eq 'Aardvark.Embree.Tests') {
        $arguments += @('--collect', 'XPlat Code Coverage', '--settings', (Join-Path $repository 'coverage.runsettings'))
    }
    & dotnet @arguments
    $testExitCode = $LASTEXITCODE
    if ($testExitCode -ne 0) {
        Write-Warning "$testProject failed or aborted (exit $testExitCode)."
        $failed = $true
    }
    if (!(Test-Path -LiteralPath $trxPath)) {
        Write-Warning "$testProject did not produce test results."
        $failed = $true
        continue
    }
    [xml] $trx = Get-Content -LiteralPath $trxPath -Raw
    $counts = $trx.TestRun.ResultSummary.Counters
    $skipped = @($trx.TestRun.Results.UnitTestResult | Where-Object { $_.outcome -eq 'NotExecuted' })
    Write-Output "$testProject results: total=$($counts.total), executed=$($counts.executed), passed=$($counts.passed), failed=$($counts.failed), skipped=$($skipped.Count)"
    foreach ($test in $skipped) { Write-Output "  Skipped: $($test.testName) $($test.Output.StdOut)" }
    if ([int]$counts.executed -eq 0 -or [int]$counts.failed -ne 0 -or $trx.TestRun.ResultSummary.outcome -ne 'Completed') {
        $failed = $true
    }
    if ($testProject -eq 'Aardvark.Embree.Tests') {
        $reports = @(Get-ChildItem -LiteralPath $results -Filter 'coverage.cobertura.xml' -Recurse)
        if ($reports.Count -eq 0) {
            Write-Warning 'Managed coverage report is missing.'
            $failed = $true
        }
        foreach ($report in $reports) {
            [xml] $coverage = Get-Content -LiteralPath $report.FullName -Raw
            if ([int]$coverage.coverage.'lines-valid' -eq 0) { $failed = $true }
            Write-Output "Managed coverage: lines=$($coverage.coverage.'line-rate'), branches=$($coverage.coverage.'branch-rate'), report=$($report.FullName)"
        }
    }
}
if ($failed) { exit 1 }
