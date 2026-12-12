# Build and validate the plugin package. -VerifyOnly is used by publish.ps1 for existing packages.
[CmdletBinding(DefaultParameterSetName = 'Pack')]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$')]
    [string]$PackageVersion,
    [string]$PackageId,
    [Parameter(ParameterSetName = 'Pack')]
    [string]$Configuration = 'Release',
    [string]$OutputPath = (Join-Path $PSScriptRoot 'nupkgs'),
    [Parameter(Mandatory = $true, ParameterSetName = 'Verify')]
    [switch]$VerifyOnly,
    [Parameter(ParameterSetName = 'Verify')]
    [string]$NupkgPath
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Read-PackageEntry($Entry) {
    $reader = [IO.StreamReader]::new($Entry.Open())
    try {
        return $reader.ReadToEnd()
    }
    finally {
        $reader.Dispose()
    }
}

function Assert-MioKitPackage([string]$Path) {
    $archive = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        $manifestEntry = $archive.GetEntry('plugin.json')
        if ($null -eq $manifestEntry) {
            throw 'The package root must contain plugin.json.'
        }
        $manifest = Read-PackageEntry $manifestEntry | ConvertFrom-Json
        if ($manifest.metadataVersion -ne '1.0') {
            throw 'plugin.json must use metadataVersion 1.0.'
        }
        foreach ($field in @('id', 'name', 'assembly', 'minSdkVersion')) {
            if ([string]::IsNullOrWhiteSpace($manifest.$field)) {
                throw "plugin.json must include a nonempty $field."
            }
        }
        foreach ($field in @('pluginVersion', 'releaseState', 'releaseDate')) {
            if ($manifest.PSObject.Properties.Name -contains $field) {
                throw "plugin.json must omit $field. Use the NuGet package version."
            }
        }
        if ($manifest.assembly -notmatch '^[^/\\]+\.dll$' -or
            $null -eq $archive.GetEntry($manifest.assembly)) {
            throw "The package root must contain the assembly '$($manifest.assembly)'."
        }
        if ($hasWebUi -and $null -eq $archive.GetEntry('ui/dist/index.html')) {
            throw 'The package must contain ui/dist/index.html. Build the frontend and pack ui/dist.'
        }
        $hostDlls = @(
            'MioKit.Sdk.dll', 'MioKit.SourceGenerate.dll', 'MioKit.Webview2.dll',
            'MioKit.Runtime.dll', 'MioKit.Framework.dll', 'MioKit.Extensions.dll',
            'Ti.Avalonia.Shadcn.dll'
        )
        $sharedDlls = $archive.Entries | Where-Object { $hostDlls -contains $_.Name }
        if ($sharedDlls) {
            throw "Remove host assemblies from the package ($($sharedDlls.Name -join ', '))."
        }

        $nuspecEntries = @($archive.Entries | Where-Object { $_.FullName -match '^[^/\\]+\.nuspec$' })
        if ($nuspecEntries.Count -ne 1) {
            throw 'The package root must contain exactly one nuspec.'
        }
        [xml]$nuspec = Read-PackageEntry $nuspecEntries[0]
        $metadata = $nuspec.package.metadata
        $actualVersion = ([string]$metadata.version).Split('+')[0]
        if ($metadata.id -ne $PackageId -or $actualVersion -ne $normalizedVersion) {
            throw "The nuspec package identity must match $PackageId@$PackageVersion."
        }

        $manifestIcon = ([string]$manifest.icon).Replace('\', '/')
        $packageIcon = ([string]$metadata.icon).Replace('\', '/')
        if ($packageIcon -cne $manifestIcon) {
            throw 'The nuspec icon path must match plugin.json.'
        }
        if ($manifestIcon -and $null -eq $archive.GetEntry($manifestIcon)) {
            throw "The package is missing the declared icon '$manifestIcon'."
        }

        $envelope = ([string]$metadata.description) | ConvertFrom-Json
        $packagedJson = $manifest | ConvertTo-Json -Compress -Depth 100
        $envelopeJson = $envelope.plugin | ConvertTo-Json -Compress -Depth 100
        if ($envelope.schema -cne 'miokit.plugin-package' -or $envelope.schemaVersion -ne 1 -or
            $envelopeJson -cne $packagedJson) {
            throw 'The nuspec description must contain the v1 MioKit envelope with the packaged plugin.json.'
        }
    }
    finally {
        $archive.Dispose()
    }
}

if (-not $VerifyOnly -or [string]::IsNullOrWhiteSpace($PackageId)) {
    $pluginDirectory = Join-Path $PSScriptRoot 'plugin'
    if (-not (Test-Path -LiteralPath $pluginDirectory -PathType Container)) {
        throw "Plugin directory '$pluginDirectory' was not found."
    }
    $projects = @(Get-ChildItem -LiteralPath $pluginDirectory -Filter '*.csproj' -File)
    if ($projects.Count -ne 1) {
        throw "Expected exactly one plugin project in '$pluginDirectory'."
    }
    $project = $projects[0]
    if ([string]::IsNullOrWhiteSpace($PackageId)) {
        $PackageId = $project.BaseName
    }
}
if ($PackageId -notmatch '^[A-Za-z0-9_][A-Za-z0-9_.-]*$') {
    throw "Specify a valid NuGet ID with -PackageId. '$PackageId' is not valid."
}

$normalizedVersion = $PackageVersion.Split('+')[0]
$packageFileName = "$PackageId.$normalizedVersion.nupkg"
$hasWebUi = Test-Path -LiteralPath (Join-Path $PSScriptRoot 'plugin/vue-ui/package.json') -PathType Leaf

if ($VerifyOnly) {
    if ([string]::IsNullOrWhiteSpace($NupkgPath)) {
        $NupkgPath = Join-Path $OutputPath $packageFileName
    }
    if (-not (Test-Path -LiteralPath $NupkgPath -PathType Leaf)) {
        throw "Package '$NupkgPath' was not found. Run pack.ps1 or use publish.ps1 -PackFirst."
    }
    $NupkgPath = (Get-Item -LiteralPath $NupkgPath).FullName
    Assert-MioKitPackage $NupkgPath
    return $NupkgPath
}

if ($hasWebUi -and -not (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'plugin/ui/dist/index.html') -PathType Leaf)) {
    throw 'Run pnpm install and pnpm build in plugin/vue-ui before packing the plugin.'
}

$null = New-Item -ItemType Directory -Path $OutputPath -Force
$stagePath = Join-Path (Get-Item -LiteralPath $OutputPath).FullName ('.pack-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $stagePath
try {
    & dotnet pack $project.FullName -c $Configuration -o $stagePath "-p:PackageId=$PackageId" "-p:PackageVersion=$PackageVersion" --nologo | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet pack failed with exit code $LASTEXITCODE."
    }

    $stagedPackage = Join-Path $stagePath $packageFileName
    if (-not (Test-Path -LiteralPath $stagedPackage -PathType Leaf)) {
        throw "dotnet pack did not produce '$packageFileName'."
    }

    Assert-MioKitPackage $stagedPackage
    $package = Move-Item -LiteralPath $stagedPackage -Destination (Join-Path $OutputPath $packageFileName) -Force -PassThru
    return $package.FullName
}
finally {
    foreach ($file in Get-ChildItem -LiteralPath $stagePath -Force -File) {
        Remove-Item -LiteralPath $file.FullName -Force
    }
    [IO.Directory]::Delete($stagePath)
}
