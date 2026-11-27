# ADR 0009 · CI and runtime images

## Context

The sample must build from a clean checkout and establish a reproducible baseline for the templates. Real integration tests need PostgreSQL, RabbitMQ, and Aspire. The gateway and three APIs also need artifacts that can run outside the source tree.

## Decision

Build the local NuGet packages before restoring consumers and enable direct and transitive dependency auditing. GitHub Actions runs the Release build, formatter, and complete test suite on a Linux runner with Docker. Collect unit test coverage separately so the architecture checks run against the original assembly metadata. Store TRX and Cobertura reports alongside the audit JSON.

Use one multi-stage Dockerfile with separate gateway, orders, inventory, and payments targets. Pack local dependencies inside the SDK build stage. Publish each application individually into the ASP.NET runtime image with the built-in unprivileged user. Use each service's runtime image both for its one-off migration job and for the HTTP process.

Exercise the resulting images against a fresh Docker network with PostgreSQL and RabbitMQ. The explicit smoke test drives a request through the gateway and checks durable order, stock, and payment results. Aspire remains the development orchestrator and verifies the broader set of distributed failure scenarios.

## Alternatives

A per-service Dockerfile would repeat shared package and SDK setup. Mounting host-built output into a runtime image would hide differences between Windows and Linux builds. Using only the Aspire suite would exercise the source projects but leave the published image entry points and content unchecked.

## Consequences

Each build verifies deployable Linux images without relying on prebuilt local packages. Image publishing and deployment require a separate release action. Coverage reports describe code instrumented by the test applications, while external process behavior is verified by end-to-end assertions.
