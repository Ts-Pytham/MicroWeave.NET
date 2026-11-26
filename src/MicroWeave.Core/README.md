# MicroWeave.Core

Application contracts and expected error handling for .NET 10 services. This package contains no transport or persistence dependencies.

- Implement `IUseCase<TRequest, TResult>` for an application operation. Register the implementation in the application's DI container and pass the request cancellation token through to asynchronous work.
- Use `Result<T>` for operations that return data and `Result` for operations without a payload. Read `Value` only after checking `IsSuccess`.
- Give expected failures stable `Error.Code` values and an `ErrorKind` so HTTP adapters and other callers can handle them consistently. Handle unexpected exceptions at the application boundary.

Licensed under Apache-2.0.
