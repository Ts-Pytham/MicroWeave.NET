# .NET templates

The local `MicroWeave.Templates` package provides two .NET CLI templates.

| Template | Output |
| --- | --- |
| `microweave` | An Aspire solution with an Ocelot gateway, shared ServiceDefaults, PostgreSQL, RabbitMQ, and a starter service. |
| `microweave-service --layout standalone` | An independently buildable service solution with ServiceDefaults and its configuration. This is the default layout. |
| `microweave-service --layout integrated` | A module under `services/<Name>` in an existing MicroWeave system. |

Both templates accept `--name` and `--output`. Use PascalCase names or dot-separated PascalCase names. The generated service route uses the lowercase service name with dots replaced by hyphens. Each service contains Domain, Application, Infrastructure, API, migrations, and unit, integration, and architecture tests. The starter example exposes a small idempotent entry API.

## Install locally

Use SDK 10.0.404 and Docker. From the repository root, prepare the feed and install the template package.

If you installed an earlier local build of the same version, run `dotnet new uninstall MicroWeave.Templates` before reinstalling.

```sh
mkdir -p artifacts/packages
dotnet pack src/MicroWeave.Core/MicroWeave.Core.csproj -c Release -o artifacts/packages
dotnet pack src/MicroWeave.Messaging.MassTransit/MicroWeave.Messaging.MassTransit.csproj -c Release -o artifacts/packages
dotnet pack src/MicroWeave.ServiceDefaults/MicroWeave.ServiceDefaults.csproj -c Release -o artifacts/packages
dotnet pack src/MicroWeave.Gateway/MicroWeave.Gateway.csproj -c Release -o artifacts/packages
dotnet pack templates/MicroWeave.Templates.csproj -c Release -o artifacts/packages
dotnet new install ./artifacts/packages/MicroWeave.Templates.0.1.0.nupkg
```

## Generate a system or service

```sh
dotnet new microweave --name Northwind.Platform --output ../northwind
dotnet new microweave-service --name Warehouse --output ../warehouse --layout standalone
```

`microweave` and `microweave-service --layout standalone` both populate `packages/` with Core, the MassTransit adapter, and ServiceDefaults. Only `microweave` bundles `MicroWeave.Gateway`, which supplies HTTP correlation and Aspire service discovery for Ocelot. The generated `NuGet.Config` maps `MicroWeave.*` to that relative directory. NuGet resolves third-party dependencies from NuGet.org. Follow each generated README to restore, test, and start the solution.

`--layout integrated` uses the host solution's `Directory.Packages.props` and `packages/` feed. Follow the system README to add the module to the solution and register it in `services.json` for AppHost and Gateway.

### Update an existing solution

For a host generated before ServiceDefaults became a package, place `MicroWeave.ServiceDefaults.0.1.0.nupkg` from `artifacts/packages/` into the host's `packages/` folder once. Add `<PackageVersion Include="MicroWeave.ServiceDefaults" Version="0.1.0" />` to its root `Directory.Packages.props`. New integrated modules now restore the package. To migrate existing APIs and the Gateway as well, swap their ServiceDefaults project reference for `PackageReference`, import `MicroWeave.ServiceDefaults` in each `Program.cs`, and remove the old project from the solution when its last consumer has migrated.

For future package updates, add the new `.nupkg` to the host feed and update the central version. Each host can customize its telemetry settings and register readiness checks in its own composition root. [ServiceDefaults configuration](../src/MicroWeave.ServiceDefaults/README.md)

CI runs the explicit template verification after the main suite. It installs the packed template in an isolated CLI home, validates the bundled package hashes, and restores and builds both solutions outside the checkout with separate package caches. The generated tests exercise readiness and liveness and route to Starter and a second module through Ocelot. [Template packaging decision](../docs/adr/0010-template-engineering.md)
