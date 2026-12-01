using DockerHelper.Api.Models;
using DockerHelper.Api.Services;

namespace DockerHelper.Api.Tests;

public class DockerfileValidatorTests
{
    private readonly DockerfileValidator _validator = new();

    [Fact]
    public void EmptyScript_ReturnsInvalidWithDF001()
    {
        var result = _validator.Validate("   \n  ");

        Assert.False(result.IsValid);
        Assert.Equal(0, result.InstructionCount);
        Assert.Contains(result.Issues, i => i.Code == "DF001" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void CommentsOnly_ReturnsInvalidWithDF001()
    {
        var result = _validator.Validate("# just a comment\n# another comment");

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "DF001" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void ValidMultiStageDockerfile_ReturnsValidWithNoIssues()
    {
        var script = """
            # syntax=docker/dockerfile:1
            ARG DOTNET_VERSION=10.0

            FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
            WORKDIR /src
            COPY . .
            RUN dotnet publish -c Release -o /app/publish

            FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
            WORKDIR /app
            COPY --from=build /app/publish .
            EXPOSE 8080/tcp
            ENTRYPOINT ["dotnet", "DockerHelper.Api.dll"]
            """;

        var result = _validator.Validate(script);

        Assert.True(result.IsValid);
        Assert.Empty(result.Issues);
        Assert.Equal(10, result.InstructionCount);
        Assert.Equal(2, result.Stages.Count);
        Assert.Equal("build", result.Stages[0].Alias);
        Assert.Equal("runtime", result.Stages[1].Alias);
    }

    [Fact]
    public void InstructionBeforeFrom_ReturnsDF002Error()
    {
        var script = """
            RUN echo hello
            FROM alpine:3.20
            """;

        var result = _validator.Validate(script);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "DF002" && i.Line == 1 && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void UnknownInstruction_ReturnsDF003Error()
    {
        var script = """
            FROM alpine:3.20
            FOOBAR something
            """;

        var result = _validator.Validate(script);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "DF003" && i.Line == 2 && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void InvalidExposePort_ReturnsDF007Error()
    {
        var script = """
            FROM alpine:3.20
            EXPOSE 99999
            EXPOSE notaport
            """;

        var result = _validator.Validate(script);

        Assert.False(result.IsValid);
        Assert.Equal(2, result.Issues.Count(i => i.Code == "DF007" && i.Severity == ValidationSeverity.Error));
    }

    [Fact]
    public void MalformedJsonExecForm_ReturnsDF009Error()
    {
        var script = """
            FROM alpine:3.20
            CMD ['echo', 'hello']
            """;

        var result = _validator.Validate(script);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "DF009" && i.Line == 2 && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void CopyMissingDestination_ReturnsDF008Error()
    {
        var script = """
            FROM alpine:3.20
            COPY only-one-arg
            """;

        var result = _validator.Validate(script);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "DF008" && i.Line == 2 && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void WarningsAndInfo_StillMarkDockerfileAsValid()
    {
        var script = """
            from ubuntu:latest
            MAINTAINER dev@example.com
            WORKDIR app
            ADD file.txt /app/file.txt
            RUN apt-get update && apt-get install curl
            CMD ["echo", "first"]
            CMD ["echo", "second"]
            """;

        var result = _validator.Validate(script);

        Assert.True(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "DF108" && i.Severity == ValidationSeverity.Info);
        Assert.Contains(result.Issues, i => i.Code == "DF102" && i.Severity == ValidationSeverity.Warning);
        Assert.Contains(result.Issues, i => i.Code == "DF101" && i.Severity == ValidationSeverity.Warning);
        Assert.Contains(result.Issues, i => i.Code == "DF105" && i.Severity == ValidationSeverity.Warning);
        Assert.Contains(result.Issues, i => i.Code == "DF106" && i.Severity == ValidationSeverity.Info);
        Assert.Contains(result.Issues, i => i.Code == "DF109" && i.Severity == ValidationSeverity.Warning);
        Assert.Contains(result.Issues, i => i.Code == "DF103" && i.Severity == ValidationSeverity.Warning);
    }

    [Fact]
    public void LineContinuations_AreJoinedAndReportedAtStartLine()
    {
        var script = """
            FROM debian:12-slim
            RUN apt-get update && \
                # comment inside continuation
                apt-get install -y curl && \
                rm -rf /var/lib/apt/lists/*
            """;

        var result = _validator.Validate(script);

        Assert.True(result.IsValid);
        Assert.Empty(result.Issues);
        Assert.Equal(2, result.InstructionCount);
    }

    [Fact]
    public void DuplicateStageAlias_ReturnsDF006Error()
    {
        var script = """
            FROM node:22-alpine AS builder
            FROM alpine:3.20 AS builder
            """;

        var result = _validator.Validate(script);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "DF006" && i.Line == 2);
    }
}
