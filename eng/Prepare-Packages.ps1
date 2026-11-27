#Requires -Version 7.0
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression.FileSystem

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$packages = Join-Path $repo 'artifacts/packages'
$release = Join-Path $repo 'artifacts/release'
$checksumFile = Join-Path $release 'packages.sha256'
$runtimeIds = @('MicroWeave.Core', 'MicroWeave.Messaging.MassTransit', 'MicroWeave.ServiceDefaults', 'MicroWeave.Gateway')
$templateId = 'MicroWeave.Templates'

function Read-ProjectXml([string] $Path) {
    [xml](Get-Content -LiteralPath (Join-Path $repo $Path) -Raw)
}

function Get-CentralVersion([xml] $Project, [string] $Id) {
    $versions = @($Project.Project.ItemGroup.PackageVersion | Where-Object Include -eq $Id)
    if ($versions.Count -ne 1 -or -not $versions[0].Version) {
        throw "Expected one central package version for $Id."
    }
    $versions[0].Version
}

New-Item -ItemType Directory -Path $packages, $release -Force | Out-Null
if (Test-Path -LiteralPath $checksumFile) {
    Remove-Item -LiteralPath $checksumFile
}

$repoVersions = Read-ProjectXml 'Directory.Packages.props'
$templateVersions = Read-ProjectXml 'templates/content/shared/Directory.Packages.props'
$projects = [ordered]@{}
$versions = @{}

foreach ($id in $runtimeIds) {
    $projects[$id] = "src/$id/$id.csproj"
    $versions[$id] = Get-CentralVersion $repoVersions $id
    $project = Read-ProjectXml $projects[$id]
    $projectVersion = $project.Project.PropertyGroup.Version ?? $project.Project.PropertyGroup.VersionPrefix
    if ($versions[$id] -ne $projectVersion -or $versions[$id] -ne (Get-CentralVersion $templateVersions $id)) {
        throw "The project, sample, and template must select the same version of $id."
    }
}

$projects[$templateId] = "templates/$templateId.csproj"
$versions[$templateId] = (Read-ProjectXml $projects[$templateId]).Project.PropertyGroup.Version

Push-Location -LiteralPath $repo
try {
    $checksums = foreach ($id in $projects.Keys) {
        $version = $versions[$id]
        dotnet pack $projects[$id] -c Release -o $packages -p:NuGetAudit=true -p:NuGetAuditMode=all | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "Packing failed for $id." }
        $fileName = "$id.$version.nupkg"
        $path = Join-Path $packages $fileName
        $archive = [IO.Compression.ZipFile]::OpenRead($path)
        try {
            $reader = [IO.StreamReader]::new($archive.GetEntry("$id.nuspec").Open())
            try { [xml]$spec = $reader.ReadToEnd() } finally { $reader.Dispose() }
            $metadata = $spec.package.metadata
            if ($metadata.id -cne $id -or $metadata.version -cne $version -or
                $metadata.license.type -cne 'expression' -or $metadata.license.'#text' -cne 'Apache-2.0' -or
                -not $metadata.readme -or -not $archive.GetEntry($metadata.readme) -or
                -not $metadata.projectUrl -or -not $metadata.repository.url) {
                throw "Invalid package metadata in $fileName."
            }
            if ($id -eq $templateId) {
                if ($metadata.packageTypes.packageType.name -ne 'Template' -or
                    -not $archive.GetEntry('content/system/.template.config/template.json') -or
                    -not $archive.GetEntry('content/service/.template.config/template.json')) {
                    throw "Missing template definitions in $fileName."
                }
            } elseif (-not $archive.GetEntry("lib/net10.0/$id.dll")) {
                throw "Missing .NET 10 assembly in $fileName."
            }
        } finally {
            $archive.Dispose()
        }

        '{0}  {1}' -f (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant(), $fileName
    }
    Set-Content -LiteralPath $checksumFile -Value $checksums -Encoding utf8
    Write-Host "Package checksums saved to $checksumFile"
} finally {
    Pop-Location
}
