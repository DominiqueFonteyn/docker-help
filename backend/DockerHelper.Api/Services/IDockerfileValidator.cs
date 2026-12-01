using DockerHelper.Api.Models;

namespace DockerHelper.Api.Services;

public interface IDockerfileValidator
{
    ValidateDockerfileResponse Validate(string? script);
}
