namespace DockerHelper.Api.Models;

public sealed record SaveDockerScriptRequest(string? Name, string? Script);

public sealed record UpdateDockerScriptRequest(string? Name, string? Script);

public sealed record DockerScriptResponse(
    int Id,
    string Name,
    string Script,
    DateTimeOffset CreatedAtUtc);
