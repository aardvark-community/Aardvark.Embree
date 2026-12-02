param([string] $PackageDirectory = 'bin/pack')

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (![IO.Path]::IsPathRooted($PackageDirectory)) { $PackageDirectory = Join-Path $repository $PackageDirectory }
$packages = @(Get-ChildItem -LiteralPath $PackageDirectory -Filter '*.nupkg' -File)
if ($packages.Count -ne 1) { throw 'Expected exactly one package to validate.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($packages[0].FullName)
try {
    $entry = @($archive.Entries | Where-Object { $_.FullName.EndsWith('.nuspec') })
    if ($entry.Count -ne 1) { throw 'Expected one nuspec.' }
    $reader = New-Object IO.StreamReader($entry[0].Open())
    try { [xml] $spec = $reader.ReadToEnd() } finally { $reader.Dispose() }
    $metadata = $spec.SelectSingleNode('//*[local-name()="metadata"]')
    if ($metadata.id -ne 'Aardvark.Embree' -or $metadata.version -ne '0.5.0') { throw 'Unexpected package identity.' }
    $base = $spec.SelectSingleNode('//*[local-name()="dependency" and @id="Aardvark.Base"]')
    if ($null -eq $base -or $base.version -ne '[5.3.28,5.4.0)') { throw 'Unexpected Aardvark.Base dependency.' }
}
finally { $archive.Dispose() }

$consumer = Join-Path ([IO.Path]::GetTempPath()) ('EmbreePackageConsumer-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $consumer | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'PackageSmoke/Program.cs') -Destination $consumer
$project = @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>
    <RestorePackagesPath>packages</RestorePackagesPath>
  </PropertyGroup>
  <ItemGroup><PackageReference Include="Aardvark.Embree" Version="0.5.0" /></ItemGroup>
</Project>
'@
$escapedFeed = [System.Security.SecurityElement]::Escape([IO.Path]::GetFullPath($PackageDirectory))
$config = @"
<configuration>
  <packageSources><clear/><add key="local" value="$escapedFeed"/><add key="nuget" value="https://api.nuget.org/v3/index.json"/></packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="Aardvark.Embree"/></packageSource>
    <packageSource key="nuget"><package pattern="*"/></packageSource>
  </packageSourceMapping>
</configuration>
"@
$encoding = New-Object Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $consumer 'Consumer.csproj'), $project, $encoding)
[IO.File]::WriteAllText((Join-Path $consumer 'NuGet.Config'), $config, $encoding)
$nativeRoot = Join-Path $repository 'libs/Native/Aardvark.Embree'
$hashes = @(Get-ChildItem -LiteralPath $nativeRoot -Recurse -File | ForEach-Object {
    @{ path = $_.FullName.Substring($nativeRoot.Length + 1).Replace('\', '/'); sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
})
if ($hashes.Count -ne 21) { throw 'Expected 21 repository native files.' }
[IO.File]::WriteAllText((Join-Path $consumer 'native-hashes.json'), (ConvertTo-Json -InputObject $hashes), $encoding)
$libraryVariables = @('LD_LIBRARY_PATH', 'DYLD_LIBRARY_PATH', 'DYLD_FALLBACK_LIBRARY_PATH')
$saved = @{}
foreach ($name in $libraryVariables) {
    $saved[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
    [Environment]::SetEnvironmentVariable($name, $null, 'Process')
}
Push-Location -LiteralPath $consumer
try {
    & dotnet run --configuration Release
    if ($LASTEXITCODE -ne 0) { throw "Package consumer failed (exit $LASTEXITCODE). Directory: $consumer" }
}
finally {
    Pop-Location
    foreach ($name in $libraryVariables) { [Environment]::SetEnvironmentVariable($name, $saved[$name], 'Process') }
}
