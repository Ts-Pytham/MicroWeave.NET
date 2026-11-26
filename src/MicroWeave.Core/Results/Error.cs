namespace MicroWeave.Core.Results;

public sealed record Error
{
    public Error(string code, string message, ErrorKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Code = code;
        Message = message;
        Kind = kind;
    }

    public string Code { get; }

    public string Message { get; }

    public ErrorKind Kind { get; }
}
