namespace BlueprintService.Domain;
public sealed class Entry(Guid id, string value)
{
    public Guid Id { get; } = id;
    public string Value { get; } = value;
}
