param([switch] $CreateGitHubRelease)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$originalToken = $env:GITHUB_TOKEN

function Invoke-DotNet([string[]] $Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments -join ' ') failed (exit $LASTEXITCODE)." }
}

if ($CreateGitHubRelease -and [string]::IsNullOrWhiteSpace($originalToken)) {
    throw 'Creating a GitHub release requires GITHUB_TOKEN.'
}

Push-Location -LiteralPath $repository
try {
    if (!$CreateGitHubRelease) { $env:GITHUB_TOKEN = $null }
    Invoke-DotNet -Arguments @('tool', 'restore')
    Invoke-DotNet -Arguments @('paket', 'restore')
    # Build directly: FAKE in aardpack 2.0.7 can prepend an empty PATH entry.
    Invoke-DotNet -Arguments @('build', 'src/Aardvark.Embree.sln', '--configuration', 'Release')
    $output = Join-Path $repository 'bin/pack'
    if (Test-Path -LiteralPath $output) {
        Get-ChildItem -LiteralPath $output -Filter 'Aardvark.Embree.*nupkg' -File | Remove-Item
    }
    $packArguments = @('aardpack', 'src/Aardvark.Embree.sln', '--skip-build', '--notag')
    if (!$CreateGitHubRelease) { $packArguments += '--no-release' }
    Invoke-DotNet -Arguments $packArguments
    if (@(Get-ChildItem -LiteralPath $output -Filter '*.nupkg' -File).Count -ne 1) {
        throw 'Packaging must produce exactly one nupkg.'
    }
}
finally {
    $env:GITHUB_TOKEN = $originalToken
    Pop-Location
}
