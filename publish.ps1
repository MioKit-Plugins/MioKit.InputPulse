# Publish an existing package or build and validate it first with -PackFirst.
[CmdletBinding(DefaultParameterSetName = 'Existing')]
param(
    [Parameter(Mandatory = $true)]
    [string]$PackageVersion,
    [string]$PackageId,
    [Parameter(ParameterSetName = 'Pack')]
    [string]$Configuration = 'Release',
    [string]$OutputPath = (Join-Path $PSScriptRoot 'nupkgs'),
    [Parameter(Mandatory = $true, ParameterSetName = 'Pack')]
    [switch]$PackFirst,
    [Parameter(ParameterSetName = 'Existing')]
    [string]$NupkgPath
)

$ErrorActionPreference = 'Stop'

function Get-MioKitEnvironmentValue([string]$Name) {
    foreach ($scope in @('Process', 'User', 'Machine')) {
        $value = [Environment]::GetEnvironmentVariable($Name, [EnvironmentVariableTarget]$scope)
        if (-not [string]::IsNullOrWhiteSpace($value)) {
            return $value
        }
    }
    throw "Set the $Name environment variable before publishing."
}

$apiKey = Get-MioKitEnvironmentValue 'miokit-nuget-apikey'
$sourceName = Get-MioKitEnvironmentValue 'miokit-nuget-name'
$sourceUrl = Get-MioKitEnvironmentValue 'miokit-nuget-url'

$packScript = Join-Path $PSScriptRoot 'pack.ps1'
$packParameters = @{
    PackageId = $PackageId
    PackageVersion = $PackageVersion
    OutputPath = $OutputPath
}
if ($PackFirst) {
    $packagePath = & $packScript @packParameters -Configuration $Configuration
} else {
    $packagePath = & $packScript @packParameters -VerifyOnly -NupkgPath $NupkgPath
}

Write-Host "Pushing $([IO.Path]::GetFileName($packagePath)) to $sourceName."
& dotnet nuget push $packagePath --source $sourceUrl --api-key $apiKey --skip-duplicate
if ($LASTEXITCODE -ne 0) {
    throw "dotnet nuget push failed with exit code $LASTEXITCODE."
}
