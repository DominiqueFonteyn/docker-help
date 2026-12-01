namespace DockerHelper.Api.Data;

public sealed class DockerScript
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Content { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
