param(
    [string] $ImageTag = 'local'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

$network = "microweave-smoke-$([Guid]::NewGuid().ToString('N'))"
$containers = [System.Collections.Generic.List[string]]::new()
$networkCreated = $false
$succeeded = $false
$password = [Guid]::NewGuid().ToString('N')
$previousGatewayUrl = [Environment]::GetEnvironmentVariable('MICROWEAVE_IMAGE_GATEWAY')

function Invoke-Docker([string[]] $DockerArguments) {
    $result = & docker @DockerArguments
    $exitCode = $LASTEXITCODE
    if ($exitCode -ne 0) {
        $result | Write-Host
        throw "Docker $($DockerArguments[0]) failed with exit code $exitCode."
    }

    $result
}

function Start-Container([string] $Alias, [string] $Image, [string[]] $Options) {
    $id = Invoke-Docker (@('run', '--detach', '--network', $network, '--network-alias', $Alias) + $Options + $Image)
    $containers.Add($id)
    $id
}

function Wait-Until([string] $Description, [scriptblock] $Condition) {
    $elapsed = [System.Diagnostics.Stopwatch]::StartNew()
    do {
        if (& $Condition) {
            return
        }

        Start-Sleep -Seconds 1
    } while ($elapsed.Elapsed.TotalSeconds -lt 90)

    throw "Timed out waiting for $Description."
}

function Get-BaseUrl([string] $Container) {
    $address = Invoke-Docker @('port', $Container, '8080/tcp')
    "http://$address"
}

function Wait-ForHttp([string] $Url) {
    Wait-Until "$Url/health" {
        try {
            (Invoke-WebRequest -Uri "$Url/health" -TimeoutSec 3 -SkipHttpErrorCheck).StatusCode -eq 200
        }
        catch {
            $false
        }
    }
}

function Get-ServiceEnvironment([string] $Service) {
    '-e', "ConnectionStrings__$Service=Host=postgres;Database=microweave_$Service;Username=postgres;Password=$password;GSS Encryption Mode=Disable",
    '-e', "ConnectionStrings__RabbitMq=amqp://microweave:$password@rabbitmq:5672/"
}

try {
    Invoke-Docker @('network', 'create', $network) | Out-Null
    $networkCreated = $true
    $database = Start-Container 'postgres' 'postgres:17.12' @('-e', "POSTGRES_PASSWORD=$password")
    $broker = Start-Container 'rabbitmq' 'rabbitmq:4.4' @('-e', 'RABBITMQ_DEFAULT_USER=microweave',
        '-e', "RABBITMQ_DEFAULT_PASS=$password")
    Wait-Until 'PostgreSQL' {
        & docker exec $database pg_isready -U postgres -h localhost *> $null
        $LASTEXITCODE -eq 0
    }
    Wait-Until 'RabbitMQ' {
        & docker exec $broker rabbitmq-diagnostics -q check_port_connectivity *> $null
        $LASTEXITCODE -eq 0
    }

    foreach ($service in 'orders', 'inventory', 'payments') {
        Invoke-Docker @('exec', $database, 'psql', '-v', 'ON_ERROR_STOP=1', '-U', 'postgres',
            '-c', "CREATE DATABASE microweave_$service") | Out-Null
        $settings = Get-ServiceEnvironment $service
        Invoke-Docker (@('run', '--rm', '--network', $network) + $settings +
            @("microweave/${service}:$ImageTag", '--migrate-only=true')) | Out-Null
        Write-Host "Applied $service migrations."
    }

    $publish = @('--publish', '127.0.0.1::8080')
    foreach ($service in 'orders', 'inventory', 'payments') {
        $options = $publish + (Get-ServiceEnvironment $service)
        if ($service -eq 'orders') {
            $options += @('-e', 'services__inventory__http__0=http://inventory:8080')
        }

        $id = Start-Container $service "microweave/${service}:$ImageTag" $options
        Wait-ForHttp (Get-BaseUrl $id)
    }

    $gateway = Start-Container 'gateway' "microweave/gateway:$ImageTag" ($publish + @(
        '-e', 'services__orders__http__0=http://orders:8080',
        '-e', 'services__inventory__http__0=http://inventory:8080',
        '-e', 'services__payments__http__0=http://payments:8080'))
    $gatewayUrl = Get-BaseUrl $gateway
    Wait-ForHttp $gatewayUrl

    [Environment]::SetEnvironmentVariable('MICROWEAVE_IMAGE_GATEWAY', $gatewayUrl)
    $testProject = Join-Path $PSScriptRoot '../tests/Samples/MicroWeave.Samples.AppHost.IntegrationTests'
    $results = Join-Path $PSScriptRoot '../artifacts/image-test-results'
    $testArguments = @('test', '--project', $testProject, '-c', 'Release', '--no-build', '--no-restore',
        '--results-directory', $results, '--', '--filter-class',
        'MicroWeave.Samples.AppHost.IntegrationTests.PublishedImagesTests', '--explicit', 'only', '--report-trx')
    & dotnet @testArguments
    if ($LASTEXITCODE -ne 0) {
        throw 'The published-image order workflow failed.'
    }

    $succeeded = $true
    Write-Host 'Container smoke passed: database migrations, HTTP readiness, order confirmation, stock and payment.'
}
finally {
    [Environment]::SetEnvironmentVariable('MICROWEAVE_IMAGE_GATEWAY', $previousGatewayUrl)
    $containers.Reverse()
    foreach ($id in $containers) {
        if (-not $succeeded) {
            & docker logs --tail 50 $id
        }

        & docker rm --force --volumes $id | Out-Null
    }

    if ($networkCreated) {
        & docker network rm $network | Out-Null
    }
}
