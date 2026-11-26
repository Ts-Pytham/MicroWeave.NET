# .NET templates

The template package is planned for the template engineering phase. `microweave` will generate a distributed solution with a gateway, AppHost, and one domain-neutral starter service. `microweave-service` will generate a standalone service or a module to add to an existing system.

Each service will have Domain, Application, Infrastructure, and API projects with unit, integration, and architecture tests. Generated tests will use xUnit and FluentAssertions with versions managed in the generated solution. Generated projects will restore Core from NuGet. Template tests will install the packed artifact, generate in an external directory, and validate the documented procedure for wiring an additional service into Aspire and Ocelot.
