# ADR 0003 · FluentAssertions for tests

## Context

Phase 2.5 standardizes assertions before integration tests and generated test projects are added. MicroWeave.NET is intended to be usable by open-source and commercial projects.

## Decision

Use FluentAssertions for assertions across all test projects, including integration tests, and keep xUnit as the test framework. Pin FluentAssertions `7.2.2` in central package management. The package is licensed under Apache-2.0. [NuGet package](https://www.nuget.org/packages/FluentAssertions/7.2.2)

## Alternatives

Built-in xUnit assertions reduce dependencies and were used in the first two phases. FluentAssertions 8 offers a newer API and requires a paid license for commercial use. [FluentAssertions licensing](https://fluentassertions.com/introduction)

## Consequences

The repository has one assertion convention for existing and future suites. Template engineering will carry the same convention into generated tests. Production code remains independent of the assertion library.

## Trade-offs

Using the permissively licensed 7.x line limits access to API changes released in later major versions. Dependency updates must account for both test compatibility and licensing.
