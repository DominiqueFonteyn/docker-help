namespace DockerHelper.Api.Models;

public sealed record ValidateDockerfileRequest(string? Script);

public enum ValidationSeverity
{
    Error,
    Warning,
    Info
}

public sealed record ValidationIssue(
    int Line,
    ValidationSeverity Severity,
    string Code,
    string Message,
    string? Suggestion = null);

public sealed record DockerfileStage(
    int Line,
    string BaseImage,
    string? Alias);

public sealed record ValidateDockerfileResponse(
    bool IsValid,
    string Summary,
    int InstructionCount,
    IReadOnlyList<DockerfileStage> Stages,
    IReadOnlyList<ValidationIssue> Issues);
