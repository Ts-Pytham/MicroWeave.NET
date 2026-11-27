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

[xml]$versionFile = Get-Content -LiteralPath (Join-Path $repo 'templates/content/shared/MicroWeave.Version.props') -Raw
$version = $versionFile.Project.PropertyGroup.MicroWeaveVersion
if (-not $version) { throw 'MicroWeave.Version.props must declare MicroWeaveVersion.' }

New-Item -ItemType Directory -Path $packages, $release -Force | Out-Null
if (Test-Path -LiteralPath $checksumFile) {
    Remove-Item -LiteralPath $checksumFile
}

$projects = [ordered]@{}

foreach ($id in $runtimeIds) {
    $projects[$id] = "src/$id/$id.csproj"
}

$projects[$templateId] = "templates/$templateId.csproj"

Push-Location -LiteralPath $repo
try {
    $checksums = foreach ($id in $projects.Keys) {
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
