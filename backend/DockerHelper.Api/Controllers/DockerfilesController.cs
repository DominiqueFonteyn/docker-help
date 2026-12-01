using DockerHelper.Api.Data;
using DockerHelper.Api.Models;
using DockerHelper.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DockerHelper.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class DockerfilesController(
    IDockerfileValidator validator,
    DockerHelperDbContext dbContext) : ControllerBase
{
    private const int MaxNameLength = 200;

    [HttpPost("validate")]
    [ProducesResponseType<ValidateDockerfileResponse>(StatusCodes.Status200OK)]
    public ActionResult<ValidateDockerfileResponse> Validate([FromBody] ValidateDockerfileRequest? request)
    {
        var result = validator.Validate(request?.Script);
        return Ok(result);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DockerScriptResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DockerScriptResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var scripts = await dbContext.DockerScripts
            .AsNoTracking()
            .OrderByDescending(s => s.CreatedAtUtc)
            .ThenByDescending(s => s.Id)
            .Select(s => new DockerScriptResponse(s.Id, s.Name, s.Content, s.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(scripts);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<DockerScriptResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DockerScriptResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var script = await dbContext.DockerScripts
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new DockerScriptResponse(s.Id, s.Name, s.Content, s.CreatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);

        if (script is null)
        {
            return NotFound();
        }

        return Ok(script);
    }

    [HttpPost]
    [ProducesResponseType<DockerScriptResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DockerScriptResponse>> Save(
        [FromBody] SaveDockerScriptRequest? request,
        CancellationToken cancellationToken)
    {
        var name = request?.Name?.Trim();
        var content = request?.Script;

        if (string.IsNullOrWhiteSpace(name))
        {
            return BadRequest(new { error = "Script name is required." });
        }

        if (name.Length > MaxNameLength)
        {
            return BadRequest(new { error = $"Script name must be at most {MaxNameLength} characters." });
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            return BadRequest(new { error = "Dockerfile script content is required." });
        }

        var entity = new DockerScript
        {
            Name = name,
            Content = content,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        dbContext.DockerScripts.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var response = new DockerScriptResponse(entity.Id, entity.Name, entity.Content, entity.CreatedAtUtc);
        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, response);
    }
}
