using DockerHelper.Api.Models;
using DockerHelper.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace DockerHelper.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class DockerfilesController(IDockerfileValidator validator) : ControllerBase
{
    [HttpPost("validate")]
    [ProducesResponseType<ValidateDockerfileResponse>(StatusCodes.Status200OK)]
    public ActionResult<ValidateDockerfileResponse> Validate([FromBody] ValidateDockerfileRequest? request)
    {
        var result = validator.Validate(request?.Script);
        return Ok(result);
    }
}
