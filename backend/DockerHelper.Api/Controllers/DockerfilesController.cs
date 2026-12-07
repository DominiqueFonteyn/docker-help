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
        var validationError = ValidateScriptInput(request?.Name, request?.Script, out var name, out var content);
        if (validationError is not null)
        {
            return BadRequest(new { error = validationError });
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

    [HttpPut("{id:int}")]
    [ProducesResponseType<DockerScriptResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DockerScriptResponse>> Update(
        int id,
        [FromBody] UpdateDockerScriptRequest? request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateScriptInput(request?.Name, request?.Script, out var name, out var content);
        if (validationError is not null)
        {
            return BadRequest(new { error = validationError });
        }

        var entity = await dbContext.DockerScripts
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (entity is null)
        {
            return NotFound();
        }

        entity.Name = name;
        entity.Content = content;
        await dbContext.SaveChangesAsync(cancellationToken);

        var response = new DockerScriptResponse(entity.Id, entity.Name, entity.Content, entity.CreatedAtUtc);
        return Ok(response);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var entity = await dbContext.DockerScripts
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (entity is null)
        {
            return NotFound();
        }

        dbContext.DockerScripts.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    private static string? ValidateScriptInput(
        string? rawName,
        string? rawContent,
        out string name,
        out string content)
    {
        name = rawName?.Trim() ?? string.Empty;
        content = rawContent ?? string.Empty;

        if (string.IsNullOrWhiteSpace(name))
        {
            return "Script name is required.";
        }

        if (name.Length > MaxNameLength)
        {
            return $"Script name must be at most {MaxNameLength} characters.";
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            return "Dockerfile script content is required.";
        }

        return null;
    }
}
