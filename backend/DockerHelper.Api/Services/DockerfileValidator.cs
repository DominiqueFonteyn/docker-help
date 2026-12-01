using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DockerHelper.Api.Models;

namespace DockerHelper.Api.Services;

public sealed partial class DockerfileValidator : IDockerfileValidator
{
    private static readonly HashSet<string> ValidInstructions = new(StringComparer.OrdinalIgnoreCase)
    {
        "FROM", "RUN", "CMD", "LABEL", "MAINTAINER", "EXPOSE", "ENV",
        "ADD", "COPY", "ENTRYPOINT", "VOLUME", "USER", "WORKDIR",
        "ARG", "ONBUILD", "STOPSIGNAL", "HEALTHCHECK", "SHELL"
    };

    private static readonly string[] ArchiveExtensions =
    [
        ".tar", ".tar.gz", ".tgz", ".tar.bz2", ".tbz2", ".tar.xz", ".txz", ".zip", ".gz", ".bz2", ".xz"
    ];

    public ValidateDockerfileResponse Validate(string? script)
    {
        var issues = new List<ValidationIssue>();
        var stages = new List<DockerfileStage>();

        if (string.IsNullOrWhiteSpace(script))
        {
            issues.Add(new ValidationIssue(
                Line: 1,
                Severity: ValidationSeverity.Error,
                Code: "DF001",
                Message: "Dockerfile script is empty.",
                Suggestion: "Start your Dockerfile with a FROM instruction, e.g. FROM alpine:3.20"));

            return BuildResponse(0, stages, issues);
        }

        var rawLines = script.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var escapeChar = ParseEscapeDirective(rawLines);
        var logicalInstructions = ParseLogicalInstructions(rawLines, escapeChar);

        if (logicalInstructions.Count == 0)
        {
            issues.Add(new ValidationIssue(
                Line: 1,
                Severity: ValidationSeverity.Error,
                Code: "DF001",
                Message: "Dockerfile contains no instructions (only comments or whitespace).",
                Suggestion: "Add at least a FROM instruction to define a base image."));

            return BuildResponse(0, stages, issues);
        }

        var hasSeenFrom = false;
        var stageAliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cmdCountInStage = 0;
        var entrypointCountInStage = 0;

        foreach (var entry in logicalInstructions)
        {
            var rawKeyword = entry.Keyword;
            var keyword = rawKeyword.ToUpperInvariant();
            var args = entry.Arguments;

            if (!ValidInstructions.Contains(keyword))
            {
                issues.Add(new ValidationIssue(
                    entry.StartLine,
                    ValidationSeverity.Error,
                    "DF003",
                    $"Unknown Dockerfile instruction '{rawKeyword}'.",
                    "Use a valid Dockerfile instruction such as FROM, RUN, COPY, WORKDIR, EXPOSE, or CMD."));
                continue;
            }

            if (rawKeyword != keyword)
            {
                issues.Add(new ValidationIssue(
                    entry.StartLine,
                    ValidationSeverity.Info,
                    "DF108",
                    $"Instruction '{rawKeyword}' should be uppercase ('{keyword}').",
                    $"Change '{rawKeyword}' to '{keyword}' to follow Dockerfile conventions."));
            }

            if (!hasSeenFrom && keyword != "FROM" && keyword != "ARG")
            {
                issues.Add(new ValidationIssue(
                    entry.StartLine,
                    ValidationSeverity.Error,
                    "DF002",
                    $"The first instruction must be FROM (or ARG before FROM), found '{keyword}'.",
                    "Move a FROM instruction above this line."));
            }

            if (string.IsNullOrWhiteSpace(args))
            {
                issues.Add(new ValidationIssue(
                    entry.StartLine,
                    ValidationSeverity.Error,
                    "DF004",
                    $"Instruction '{keyword}' requires arguments.",
                    $"Provide valid arguments after {keyword}."));
                continue;
            }

            switch (keyword)
            {
                case "FROM":
                    hasSeenFrom = true;
                    cmdCountInStage = 0;
                    entrypointCountInStage = 0;
                    ValidateFrom(entry.StartLine, args, stages, stageAliases, issues);
                    break;

                case "MAINTAINER":
                    issues.Add(new ValidationIssue(
                        entry.StartLine,
                        ValidationSeverity.Warning,
                        "DF101",
                        "MAINTAINER is deprecated.",
                        "Use LABEL org.opencontainers.image.authors=\"your-name\" instead."));
                    break;

                case "CMD":
                    cmdCountInStage++;
                    if (cmdCountInStage > 1)
                    {
                        issues.Add(new ValidationIssue(
                            entry.StartLine,
                            ValidationSeverity.Warning,
                            "DF103",
                            "Multiple CMD instructions found in the same build stage.",
                            "Only the last CMD instruction takes effect; remove redundant CMD instructions."));
                    }
                    ValidateOptionalJsonExecForm(entry.StartLine, keyword, args, issues);
                    break;

                case "ENTRYPOINT":
                    entrypointCountInStage++;
                    if (entrypointCountInStage > 1)
                    {
                        issues.Add(new ValidationIssue(
                            entry.StartLine,
                            ValidationSeverity.Warning,
                            "DF104",
                            "Multiple ENTRYPOINT instructions found in the same build stage.",
                            "Only the last ENTRYPOINT instruction takes effect; remove redundant ENTRYPOINT instructions."));
                    }
                    ValidateOptionalJsonExecForm(entry.StartLine, keyword, args, issues);
                    break;

                case "RUN":
                    ValidateRun(entry.StartLine, args, issues);
                    break;

                case "EXPOSE":
                    ValidateExpose(entry.StartLine, args, issues);
                    break;

                case "COPY":
                    ValidateCopyOrAdd(entry.StartLine, "COPY", args, stageAliases, stages.Count, issues);
                    break;

                case "ADD":
                    ValidateCopyOrAdd(entry.StartLine, "ADD", args, stageAliases, stages.Count, issues);
                    break;

                case "ENV":
                case "LABEL":
                    ValidateKeyValueInstruction(entry.StartLine, keyword, args, issues);
                    break;

                case "WORKDIR":
                    ValidateWorkdir(entry.StartLine, args, issues);
                    break;

                case "VOLUME":
                    ValidateOptionalJsonExecForm(entry.StartLine, keyword, args, issues);
                    break;

                case "SHELL":
                    if (!args.TrimStart().StartsWith('['))
                    {
                        issues.Add(new ValidationIssue(
                            entry.StartLine,
                            ValidationSeverity.Error,
                            "DF012",
                            "SHELL instruction must be written in JSON array form.",
                            "Example: SHELL [\"/bin/bash\", \"-c\"]"));
                    }
                    else
                    {
                        ValidateJsonArray(entry.StartLine, keyword, args, minElements: 1, issues);
                    }
                    break;

                case "HEALTHCHECK":
                    ValidateHealthcheck(entry.StartLine, args, issues);
                    break;
            }
        }

        if (!hasSeenFrom && !issues.Any(i => i.Code == "DF002"))
        {
            issues.Add(new ValidationIssue(
                logicalInstructions[0].StartLine,
                ValidationSeverity.Error,
                "DF002",
                "Dockerfile must contain at least one FROM instruction.",
                "Add a FROM instruction, e.g. FROM node:22-alpine"));
        }

        return BuildResponse(logicalInstructions.Count, stages, issues);
    }

    private static char ParseEscapeDirective(string[] rawLines)
    {
        foreach (var rawLine in rawLines)
        {
            var trimmed = rawLine.Trim();
            if (!trimmed.StartsWith('#'))
            {
                break;
            }

            var match = DirectiveRegex().Match(trimmed);
            if (!match.Success)
            {
                break;
            }

            var key = match.Groups["key"].Value;
            var value = match.Groups["value"].Value.Trim();
            if (key.Equals("escape", StringComparison.OrdinalIgnoreCase) && value.Length == 1 && (value[0] == '\\' || value[0] == '`'))
            {
                return value[0];
            }
        }

        return '\\';
    }

    private static List<LogicalInstruction> ParseLogicalInstructions(string[] rawLines, char escapeChar)
    {
        var result = new List<LogicalInstruction>();
        var currentLineBuffer = new StringBuilder();
        var startLine = -1;

        for (var i = 0; i < rawLines.Length; i++)
        {
            var lineNumber = i + 1;
            var line = rawLines[i];
            var trimmed = line.Trim();

            if (startLine == -1)
            {
                if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith('#'))
                {
                    continue;
                }

                startLine = lineNumber;
            }
            else if (trimmed.StartsWith('#'))
            {
                // Comments inside line continuations are ignored by Docker
                continue;
            }

            var trimmedEnd = line.TrimEnd();
            var hasContinuation = trimmedEnd.Length > 0 && trimmedEnd[^1] == escapeChar;

            if (hasContinuation)
            {
                currentLineBuffer.Append(trimmedEnd[..^1]);
                currentLineBuffer.Append(' ');
            }
            else
            {
                currentLineBuffer.Append(trimmedEnd);
                var fullInstruction = currentLineBuffer.ToString().Trim();
                if (!string.IsNullOrEmpty(fullInstruction))
                {
                    var (keyword, arguments) = SplitInstruction(fullInstruction);
                    result.Add(new LogicalInstruction(startLine, keyword, arguments));
                }

                currentLineBuffer.Clear();
                startLine = -1;
            }
        }

        if (startLine != -1 && currentLineBuffer.Length > 0)
        {
            var fullInstruction = currentLineBuffer.ToString().Trim();
            if (!string.IsNullOrEmpty(fullInstruction))
            {
                var (keyword, arguments) = SplitInstruction(fullInstruction);
                result.Add(new LogicalInstruction(startLine, keyword, arguments));
            }
        }

        return result;
    }

    private static (string Keyword, string Arguments) SplitInstruction(string line)
    {
        var idx = 0;
        while (idx < line.Length && !char.IsWhiteSpace(line[idx]))
        {
            idx++;
        }

        var keyword = line[..idx];
        var arguments = idx < line.Length ? line[idx..].Trim() : string.Empty;
        return (keyword, arguments);
    }

    private static void ValidateFrom(
        int line,
        string args,
        List<DockerfileStage> stages,
        HashSet<string> stageAliases,
        List<ValidationIssue> issues)
    {
        var tokens = SplitWhitespaceTokens(args);
        var idx = 0;

        while (idx < tokens.Count && tokens[idx].StartsWith("--", StringComparison.Ordinal))
        {
            if (!tokens[idx].StartsWith("--platform=", StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new ValidationIssue(
                    line,
                    ValidationSeverity.Error,
                    "DF005",
                    $"Unknown flag '{tokens[idx]}' in FROM instruction.",
                    "Only --platform=<platform> is supported on FROM."));
            }
            idx++;
        }

        if (idx >= tokens.Count)
        {
            issues.Add(new ValidationIssue(
                line,
                ValidationSeverity.Error,
                "DF005",
                "FROM instruction is missing a base image.",
                "Specify a base image, e.g. FROM mcr.microsoft.com/dotnet/aspnet:10.0"));
            return;
        }

        var image = tokens[idx++];
        string? alias = null;

        if (idx < tokens.Count)
        {
            if (tokens[idx].Equals("AS", StringComparison.OrdinalIgnoreCase) && idx + 1 < tokens.Count && idx + 2 == tokens.Count)
            {
                alias = tokens[idx + 1];
                if (!StageNameRegex().IsMatch(alias))
                {
                    issues.Add(new ValidationIssue(
                        line,
                        ValidationSeverity.Error,
                        "DF005",
                        $"Invalid stage alias '{alias}' in FROM instruction.",
                        "Stage names must start with a letter or digit and contain only letters, digits, '.', '_', or '-'."));
                }
                else if (!stageAliases.Add(alias))
                {
                    issues.Add(new ValidationIssue(
                        line,
                        ValidationSeverity.Error,
                        "DF006",
                        $"Duplicate build stage name '{alias}'.",
                        "Use a unique stage alias for each FROM ... AS <name> instruction."));
                }
            }
            else
            {
                issues.Add(new ValidationIssue(
                    line,
                    ValidationSeverity.Error,
                    "DF005",
                    $"Invalid FROM syntax near '{string.Join(' ', tokens.Skip(idx))}'.",
                    "Expected format: FROM [--platform=<platform>] <image>[:<tag>] [AS <name>]"));
            }
        }

        stages.Add(new DockerfileStage(line, image, alias));

        // Warn on unpinned :latest or missing tag (skip scratch, variables, digest, or references to previous stages)
        var isScratch = image.Equals("scratch", StringComparison.OrdinalIgnoreCase);
        var hasVariable = image.Contains('$');
        var hasDigest = image.Contains('@');
        var isExistingStage = stageAliases.Contains(image) && !string.Equals(image, alias, StringComparison.OrdinalIgnoreCase);

        if (!isScratch && !hasVariable && !hasDigest && !isExistingStage)
        {
            var lastSlash = image.LastIndexOf('/');
            var colonAfterSlash = image.IndexOf(':', lastSlash + 1);
            if (colonAfterSlash == -1)
            {
                issues.Add(new ValidationIssue(
                    line,
                    ValidationSeverity.Warning,
                    "DF102",
                    $"Base image '{image}' does not specify a version tag.",
                    $"Pin an explicit tag (e.g. {image}:<version>) for reproducible builds."));
            }
            else
            {
                var tag = image[(colonAfterSlash + 1)..];
                if (tag.Equals("latest", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new ValidationIssue(
                        line,
                        ValidationSeverity.Warning,
                        "DF102",
                        $"Base image '{image}' uses the mutable ':latest' tag.",
                        "Pin a specific version tag instead of ':latest' for reproducible builds."));
                }
            }
        }
    }

    private static void ValidateRun(int line, string args, List<ValidationIssue> issues)
    {
        var trimmed = args.TrimStart();
        // Strip leading RUN flags like --mount=..., --network=..., --security=...
        while (trimmed.StartsWith("--", StringComparison.Ordinal))
        {
            var spaceIdx = trimmed.IndexOf(' ');
            if (spaceIdx < 0)
            {
                issues.Add(new ValidationIssue(
                    line,
                    ValidationSeverity.Error,
                    "DF004",
                    "RUN instruction has flags but no command to execute.",
                    "Add a command after the RUN flags."));
                return;
            }
            trimmed = trimmed[(spaceIdx + 1)..].TrimStart();
        }

        if (trimmed.StartsWith('['))
        {
            ValidateJsonArray(line, "RUN", trimmed, minElements: 1, issues);
            return;
        }

        if (AptGetInstallRegex().IsMatch(trimmed) && !AptGetYesFlagRegex().IsMatch(trimmed))
        {
            issues.Add(new ValidationIssue(
                line,
                ValidationSeverity.Warning,
                "DF109",
                "'apt-get install' used without '-y' or '--yes'.",
                "Add '-y' so package installation runs non-interactively during docker build."));
        }

        if (StandaloneCdRegex().IsMatch(trimmed))
        {
            issues.Add(new ValidationIssue(
                line,
                ValidationSeverity.Warning,
                "DF110",
                "Standalone 'RUN cd ...' does not persist across subsequent instructions.",
                "Use the WORKDIR instruction to change the working directory."));
        }
    }

    private static void ValidateExpose(int line, string args, List<ValidationIssue> issues)
    {
        var tokens = SplitWhitespaceTokens(args);
        foreach (var token in tokens)
        {
            if (token.StartsWith('$'))
            {
                continue;
            }

            var match = ExposePortRegex().Match(token);
            if (!match.Success)
            {
                issues.Add(new ValidationIssue(
                    line,
                    ValidationSeverity.Error,
                    "DF007",
                    $"Invalid EXPOSE port specification '{token}'.",
                    "Use a port number between 1 and 65535 with optional /tcp or /udp, e.g. EXPOSE 8080 or EXPOSE 8080/tcp."));
                continue;
            }

            var startPort = int.Parse(match.Groups["start"].Value);
            var endPortGroup = match.Groups["end"];
            if (startPort is < 1 or > 65535)
            {
                issues.Add(new ValidationIssue(
                    line,
                    ValidationSeverity.Error,
                    "DF007",
                    $"Port {startPort} in EXPOSE is out of valid range (1-65535).",
                    "Specify a port number between 1 and 65535."));
            }

            if (endPortGroup.Success)
            {
                var endPort = int.Parse(endPortGroup.Value);
                if (endPort is < 1 or > 65535 || endPort < startPort)
                {
                    issues.Add(new ValidationIssue(
                        line,
                        ValidationSeverity.Error,
                        "DF007",
                        $"Invalid port range '{token}' in EXPOSE.",
                        "Ensure both ports are between 1 and 65535 and the end port is greater than or equal to the start port."));
                }
            }
        }
    }

    private static void ValidateCopyOrAdd(
        int line,
        string keyword,
        string args,
        HashSet<string> stageAliases,
        int stageCount,
        List<ValidationIssue> issues)
    {
        var trimmed = args.TrimStart();
        var tokens = new List<string>();
        string? fromFlag = null;

        // Parse leading --flags
        while (trimmed.StartsWith("--", StringComparison.Ordinal))
        {
            var spaceIdx = trimmed.IndexOfAny([' ', '\t']);
            var flag = spaceIdx < 0 ? trimmed : trimmed[..spaceIdx];
            if (keyword == "COPY" && flag.StartsWith("--from=", StringComparison.OrdinalIgnoreCase))
            {
                fromFlag = flag["--from=".Length..];
            }

            trimmed = spaceIdx < 0 ? string.Empty : trimmed[(spaceIdx + 1)..].TrimStart();
        }

        if (fromFlag is not null)
        {
            var isStageIndex = int.TryParse(fromFlag, out var stageIdx);
            var looksLikeExternalImage = fromFlag.Contains(':') || fromFlag.Contains('/') || fromFlag.Contains('@');
            if (isStageIndex)
            {
                if (stageIdx < 0 || stageIdx >= stageCount - 1)
                {
                    issues.Add(new ValidationIssue(
                        line,
                        ValidationSeverity.Warning,
                        "DF107",
                        $"COPY --from={fromFlag} references a stage index that does not match an earlier stage.",
                        "Verify the stage index or use a named stage alias (FROM ... AS <name>)."));
                }
            }
            else if (!looksLikeExternalImage && !stageAliases.Contains(fromFlag))
            {
                issues.Add(new ValidationIssue(
                    line,
                    ValidationSeverity.Warning,
                    "DF107",
                    $"COPY --from={fromFlag} does not match any earlier build stage alias.",
                    "Define an earlier stage with 'FROM <image> AS " + fromFlag + "' or specify a full image reference."));
            }
        }

        if (string.IsNullOrWhiteSpace(trimmed))
        {
            issues.Add(new ValidationIssue(
                line,
                ValidationSeverity.Error,
                "DF008",
                $"{keyword} requires at least a source and a destination.",
                $"Example: {keyword} . /app"));
            return;
        }

        if (trimmed.StartsWith('['))
        {
            var elements = ValidateJsonArray(line, keyword, trimmed, minElements: 2, issues);
            if (elements is not null)
            {
                tokens.AddRange(elements);
            }
        }
        else
        {
            tokens.AddRange(SplitWhitespaceTokens(trimmed));
            if (tokens.Count < 2)
            {
                issues.Add(new ValidationIssue(
                    line,
                    ValidationSeverity.Error,
                    "DF008",
                    $"{keyword} requires at least a source and a destination path.",
                    $"Example: {keyword} ./src /app/src"));
                return;
            }
        }

        if (keyword == "ADD" && tokens.Count >= 2)
        {
            var sources = tokens.Take(tokens.Count - 1);
            var usesAddFeature = sources.Any(src =>
                src.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                src.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                ArchiveExtensions.Any(ext => src.EndsWith(ext, StringComparison.OrdinalIgnoreCase)));

            if (!usesAddFeature)
            {
                issues.Add(new ValidationIssue(
                    line,
                    ValidationSeverity.Info,
                    "DF106",
                    "Prefer COPY over ADD for copying local files.",
                    "Use COPY unless you specifically need automatic archive extraction or remote URL fetching."));
            }
        }
    }

    private static void ValidateKeyValueInstruction(int line, string keyword, string args, List<ValidationIssue> issues)
    {
        var tokens = SplitWhitespaceTokens(args);
        if (tokens.Count == 1 && !tokens[0].Contains('='))
        {
            issues.Add(new ValidationIssue(
                line,
                ValidationSeverity.Error,
                "DF010",
                $"{keyword} requires a key and a value.",
                $"Use '{keyword} KEY=VALUE' syntax."));
        }
    }

    private static void ValidateWorkdir(int line, string args, List<ValidationIssue> issues)
    {
        var path = args.Trim().Trim('"', '\'');
        var isAbsolute = path.StartsWith('/') ||
                         path.StartsWith('$') ||
                         (path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' && (path[2] == '\\' || path[2] == '/'));

        if (!isAbsolute)
        {
            issues.Add(new ValidationIssue(
                line,
                ValidationSeverity.Warning,
                "DF105",
                $"WORKDIR '{path}' uses a relative path.",
                $"Use an absolute path (e.g. WORKDIR /{path.TrimStart('.', '/')}) for clarity and predictability."));
        }
    }

    private static void ValidateHealthcheck(int line, string args, List<ValidationIssue> issues)
    {
        var trimmed = args.Trim();
        if (trimmed.Equals("NONE", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var tokens = SplitWhitespaceTokens(trimmed);
        var idx = 0;
        while (idx < tokens.Count && tokens[idx].StartsWith("--", StringComparison.Ordinal))
        {
            idx++;
        }

        if (idx >= tokens.Count || !tokens[idx].Equals("CMD", StringComparison.OrdinalIgnoreCase) || idx + 1 >= tokens.Count)
        {
            issues.Add(new ValidationIssue(
                line,
                ValidationSeverity.Error,
                "DF011",
                "Invalid HEALTHCHECK syntax.",
                "Use 'HEALTHCHECK NONE' or 'HEALTHCHECK [OPTIONS] CMD <command>'."));
        }
    }

    private static void ValidateOptionalJsonExecForm(int line, string keyword, string args, List<ValidationIssue> issues)
    {
        var trimmed = args.Trim();
        if (trimmed.StartsWith('['))
        {
            ValidateJsonArray(line, keyword, trimmed, minElements: 1, issues);
        }
    }

    private static List<string>? ValidateJsonArray(int line, string keyword, string json, int minElements, List<ValidationIssue> issues)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                issues.Add(new ValidationIssue(
                    line,
                    ValidationSeverity.Error,
                    "DF009",
                    $"Invalid JSON array syntax in {keyword} instruction.",
                    $"Use a valid JSON array of double-quoted strings, e.g. {keyword} [\"executable\", \"arg1\"]"));
                return null;
            }

            var items = new List<string>();
            foreach (var element in doc.RootElement.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.String)
                {
                    issues.Add(new ValidationIssue(
                        line,
                        ValidationSeverity.Error,
                        "DF009",
                        $"All elements in {keyword} JSON array must be strings.",
                        "Wrap every element in double quotes."));
                    return null;
                }

                items.Add(element.GetString() ?? string.Empty);
            }

            if (items.Count < minElements)
            {
                issues.Add(new ValidationIssue(
                    line,
                    ValidationSeverity.Error,
                    minElements >= 2 ? "DF008" : "DF009",
                    $"{keyword} JSON array must contain at least {minElements} element(s).",
                    $"Provide at least {minElements} string argument(s) inside the JSON array."));
                return null;
            }

            return items;
        }
        catch (JsonException)
        {
            issues.Add(new ValidationIssue(
                line,
                ValidationSeverity.Error,
                "DF009",
                $"Malformed JSON array in {keyword} instruction.",
                "JSON exec form requires valid JSON with double quotes (not single quotes) and matching brackets."));
            return null;
        }
    }

    private static List<string> SplitWhitespaceTokens(string input)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        char? quote = null;

        foreach (var ch in input)
        {
            if (quote is not null)
            {
                if (ch == quote)
                {
                    quote = null;
                }
                else
                {
                    current.Append(ch);
                }
            }
            else if (ch is '"' or '\'')
            {
                quote = ch;
            }
            else if (char.IsWhiteSpace(ch))
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
            }
            else
            {
                current.Append(ch);
            }
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }

    private static ValidateDockerfileResponse BuildResponse(
        int instructionCount,
        List<DockerfileStage> stages,
        List<ValidationIssue> issues)
    {
        var orderedIssues = issues
            .OrderBy(i => i.Line)
            .ThenBy(i => i.Severity)
            .ToList();

        var errorCount = orderedIssues.Count(i => i.Severity == ValidationSeverity.Error);
        var warningCount = orderedIssues.Count(i => i.Severity == ValidationSeverity.Warning);
        var infoCount = orderedIssues.Count(i => i.Severity == ValidationSeverity.Info);
        var isValid = errorCount == 0;

        string summary;
        if (isValid && warningCount == 0 && infoCount == 0)
        {
            summary = $"Dockerfile is valid ({instructionCount} instruction{(instructionCount == 1 ? "" : "s")}, {stages.Count} stage{(stages.Count == 1 ? "" : "s")}).";
        }
        else if (isValid)
        {
            summary = $"Dockerfile is valid with {warningCount} warning{(warningCount == 1 ? "" : "s")} and {infoCount} suggestion{(infoCount == 1 ? "" : "s")}.";
        }
        else
        {
            summary = $"Dockerfile is invalid: found {errorCount} error{(errorCount == 1 ? "" : "s")}" +
                      (warningCount > 0 ? $" and {warningCount} warning{(warningCount == 1 ? "" : "s")}" : "") + ".";
        }

        return new ValidateDockerfileResponse(
            IsValid: isValid,
            Summary: summary,
            InstructionCount: instructionCount,
            Stages: stages,
            Issues: orderedIssues);
    }

    private sealed record LogicalInstruction(int StartLine, string Keyword, string Arguments);

    [GeneratedRegex(@"^#\s*(?<key>[a-zA-Z]+)\s*=\s*(?<value>.+)$")]
    private static partial Regex DirectiveRegex();

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]*$")]
    private static partial Regex StageNameRegex();

    [GeneratedRegex(@"^(?<start>\d+)(?:-(?<end>\d+))?(?:/(?:tcp|udp))?$", RegexOptions.IgnoreCase)]
    private static partial Regex ExposePortRegex();

    [GeneratedRegex(@"\bapt-get\s+.*\binstall\b", RegexOptions.IgnoreCase)]
    private static partial Regex AptGetInstallRegex();

    [GeneratedRegex(@"(?:^|\s)(?:-[a-zA-Z]*y[a-zA-Z]*|--yes|--assume-yes)(?:\s|$)")]
    private static partial Regex AptGetYesFlagRegex();

    [GeneratedRegex(@"^cd\s+[^&;|]+$", RegexOptions.IgnoreCase)]
    private static partial Regex StandaloneCdRegex();
}
