# .NET templates

The local `MicroWeave.Templates` package provides two .NET CLI templates.

| Template | Output |
| --- | --- |
| `microweave` | An Aspire solution with an Ocelot gateway, shared ServiceDefaults, PostgreSQL, RabbitMQ, and a starter service. |
| `microweave-service --layout standalone` | An independently buildable service solution with ServiceDefaults and its configuration. This is the default layout. |
| `microweave-service --layout integrated` | A module under `services/<Name>` in an existing MicroWeave system. |

Both templates accept `--name` and `--output`. Use PascalCase names or dot-separated PascalCase names. The generated service route uses the lowercase service name with dots replaced by hyphens. Each service contains Domain, Application, Infrastructure, API, migrations, and unit, integration, and architecture tests. The starter example exposes a small idempotent entry API.

## Install locally

Use SDK 10.0.404 and Docker. Install the `.nupkg` from the release artifacts. When building it yourself, run the packaging script from the repository root with PowerShell 7.

If you installed an earlier local build of the same version, run `dotnet new uninstall MicroWeave.Templates` before reinstalling.

```powershell
pwsh -File ./eng/Prepare-Packages.ps1
[xml]$release = Get-Content ./templates/content/shared/MicroWeave.Version.props -Raw
$version = $release.Project.PropertyGroup.MicroWeaveVersion
dotnet new install "./artifacts/packages/MicroWeave.Templates.$version.nupkg"
```

## Install from NuGet.org after publication

From your project workspace, install the published template by ID. This selects the latest stable release. Add `@VERSION` to select a specific published version. If the same version is installed from a local file, uninstall it first with `dotnet new uninstall MicroWeave.Templates`.

```sh
dotnet new install MicroWeave.Templates --nuget-source https://api.nuget.org/v3/index.json
```

The public installer uses the same bundled feed layout as the local installer. [Template CLI reference](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-new-install)

## Generate a system or service

```sh
dotnet new microweave --name Northwind.Platform --output ../northwind
dotnet new microweave-service --name Warehouse --output ../warehouse --layout standalone
```

`microweave` and `microweave-service --layout standalone` both populate `packages/` with Core, the MassTransit adapter, and ServiceDefaults. Only `microweave` bundles `MicroWeave.Gateway`, which supplies HTTP correlation and Aspire service discovery for Ocelot. The generated `NuGet.Config` maps `MicroWeave.*` to that relative directory. NuGet resolves third-party dependencies from NuGet.org. Follow each generated README to restore, test, and start the solution.

`--layout integrated` uses the host solution's `Directory.Packages.props` and `packages/` feed. Follow the system README to add the module to the solution and register it in `services.json` for AppHost and Gateway.

### Update an existing solution

For a host generated before ServiceDefaults became a package, place `MicroWeave.ServiceDefaults.0.1.0.nupkg` from `artifacts/packages/` into the host's `packages/` folder once. Add `<PackageVersion Include="MicroWeave.ServiceDefaults" Version="0.1.0" />` to its root `Directory.Packages.props`. New integrated modules now restore the package. To migrate existing APIs and the Gateway as well, swap their ServiceDefaults project reference for `PackageReference`, import `MicroWeave.ServiceDefaults` in each `Program.cs`, and remove the old project from the solution when its last consumer has migrated.

For future package updates, add the new `.nupkg` to the host feed and update the central version. Installing a newer template changes future generation, and existing projects can merge desired source changes from a side-by-side generation. Each host can customize its telemetry settings and register readiness checks in its own composition root. [Upgrade workflow](../docs/releases.md#upgrade-an-existing-project) · [ServiceDefaults configuration](../src/MicroWeave.ServiceDefaults/README.md)

CI runs the explicit template verification after the main suite. It installs the packed template in an isolated CLI home, validates the bundled package hashes, and restores and builds both solutions outside the checkout with separate package caches. The generated tests exercise readiness and liveness and route to Starter and a second module through Ocelot. [Template packaging decision](../docs/adr/0010-template-engineering.md)
