# Contributing to MicroWeave.NET

## Tests

Follow the [build and test instructions](README.md#build-and-test) to prepare the local packages and run the solution. The [operations guide](docs/operations.md) shows how to reproduce CI reporting and run the published-image test.

Use xUnit to define and run tests, and FluentAssertions for assertions. This applies to unit, integration, architecture, end-to-end, and template tests, including the tests delivered in generated projects. Add a `PackageReference` to `FluentAssertions` in each test project and manage its version centrally. Generated solutions will define the version in their own `Directory.Packages.props`.

Use assertions that match the behavior being tested. For example, use `BeSameAs` for reference identity, `Contain` for collection membership, and `ThrowExactly<TException>` when the exact exception type is part of the contract. Await asynchronous exception assertions. Check the parameter name when it is part of the behavior.

The repository pins FluentAssertions 7.2.2 to keep the test suite usable under Apache-2.0, including in commercial projects. Review the license when changing major versions. [ADR 0003](docs/adr/0003-test-assertions.md)
