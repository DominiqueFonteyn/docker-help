using DockerHelper.Api.Controllers;
using DockerHelper.Api.Data;
using DockerHelper.Api.Models;
using DockerHelper.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DockerHelper.Api.Tests;

public class DockerfilesControllerTests
{
    private static DockerHelperDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<DockerHelperDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new DockerHelperDbContext(options);
    }

    [Fact]
    public async Task Save_ValidScript_PersistsToDatabaseAndReturnsCreated()
    {
        await using var dbContext = CreateDbContext();
        var controller = new DockerfilesController(new DockerfileValidator(), dbContext);

        var actionResult = await controller.Save(
            new SaveDockerScriptRequest("  Alpine Base  ", "FROM alpine:3.20\nCMD [\"sh\"]"),
            CancellationToken.None);

        var createdResult = Assert.IsType<CreatedAtActionResult>(actionResult.Result);
        var response = Assert.IsType<DockerScriptResponse>(createdResult.Value);

        Assert.True(response.Id > 0);
        Assert.Equal("Alpine Base", response.Name);
        Assert.Equal("FROM alpine:3.20\nCMD [\"sh\"]", response.Script);
        Assert.NotEqual(default, response.CreatedAtUtc);

        var saved = await dbContext.DockerScripts.SingleAsync();
        Assert.Equal(response.Id, saved.Id);
        Assert.Equal("Alpine Base", saved.Name);
        Assert.Equal("FROM alpine:3.20\nCMD [\"sh\"]", saved.Content);
    }

    [Theory]
    [InlineData(null, "FROM alpine:3.20")]
    [InlineData("", "FROM alpine:3.20")]
    [InlineData("   ", "FROM alpine:3.20")]
    [InlineData("Valid Name", null)]
    [InlineData("Valid Name", "")]
    [InlineData("Valid Name", "   \n  ")]
    public async Task Save_MissingNameOrScript_ReturnsBadRequest(string? name, string? script)
    {
        await using var dbContext = CreateDbContext();
        var controller = new DockerfilesController(new DockerfileValidator(), dbContext);

        var actionResult = await controller.Save(
            new SaveDockerScriptRequest(name, script),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Empty(dbContext.DockerScripts);
    }

    [Fact]
    public async Task Save_NameExceedingMaxLength_ReturnsBadRequest()
    {
        await using var dbContext = CreateDbContext();
        var controller = new DockerfilesController(new DockerfileValidator(), dbContext);

        var tooLongName = new string('a', 201);
        var actionResult = await controller.Save(
            new SaveDockerScriptRequest(tooLongName, "FROM alpine:3.20"),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        Assert.Empty(dbContext.DockerScripts);
    }

    [Fact]
    public async Task GetAll_ReturnsSavedScriptsOrderedNewestFirst()
    {
        await using var dbContext = CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        dbContext.DockerScripts.AddRange(
            new DockerScript { Name = "Older", Content = "FROM alpine:3.19", CreatedAtUtc = now.AddMinutes(-10) },
            new DockerScript { Name = "Newer", Content = "FROM alpine:3.20", CreatedAtUtc = now });
        await dbContext.SaveChangesAsync();

        var controller = new DockerfilesController(new DockerfileValidator(), dbContext);
        var actionResult = await controller.GetAll(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        var scripts = Assert.IsAssignableFrom<IReadOnlyList<DockerScriptResponse>>(okResult.Value);

        Assert.Equal(2, scripts.Count);
        Assert.Equal("Newer", scripts[0].Name);
        Assert.Equal("Older", scripts[1].Name);
    }

    [Fact]
    public async Task GetById_ReturnsScriptWhenFoundAndNotFoundWhenMissing()
    {
        await using var dbContext = CreateDbContext();
        var entity = new DockerScript
        {
            Name = "Node API",
            Content = "FROM node:22-alpine",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        dbContext.DockerScripts.Add(entity);
        await dbContext.SaveChangesAsync();

        var controller = new DockerfilesController(new DockerfileValidator(), dbContext);

        var foundResult = await controller.GetById(entity.Id, CancellationToken.None);
        var okResult = Assert.IsType<OkObjectResult>(foundResult.Result);
        var script = Assert.IsType<DockerScriptResponse>(okResult.Value);
        Assert.Equal("Node API", script.Name);

        var missingResult = await controller.GetById(9999, CancellationToken.None);
        Assert.IsType<NotFoundResult>(missingResult.Result);
    }
}
