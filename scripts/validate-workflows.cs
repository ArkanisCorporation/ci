#!/usr/bin/env -S dotnet --
#:property TargetFramework=net10.0
#:property Nullable=enable
#:property ManagePackageVersionsCentrally=false
#:property RestorePackagesWithLockFile=false
#:property EnableAotAnalyzer=false
#:package CliWrap@3.9.0
#:package YamlDotNet@18.1.0

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CliWrap;
using CliWrap.Buffered;
using YamlDotNet.Serialization;

/*
 * Summary:
 *   Validates the public GitHub Actions platform contract.
 *
 * Remarks:
 *   Run with `dotnet run --file scripts/validate-workflows.cs`.
 *   The script emits diagnostics only and does not modify repository files.
 *   Every non-relative `uses:` reference under `.github/**` must use a version tag.
 */

var repoRoot = FindRepositoryRoot();
Directory.SetCurrentDirectory(repoRoot);

const string ActionlintVersion = "1.7.12";

var failures = new List<string>();

ValidateWorkflowInputSchemas();
ValidateWorkflowInputsMatchSchemas();
ValidateWorkflows();
ValidateArtifactUploadDebugExclusions();
ValidateArtifactUploadBestEffortContract();
ValidateRunnerSelectionInputContract();
ValidateWorkflowCatalogDiagrams();
ValidateJobDisplayNameContract();
ValidateStepDisplayNameContract();
ValidateCompositeActions();
ValidateDotNetActionFileScriptBuildIsolation();
ValidateContainerPublishContract();
ValidateGenericContainerPublishContract();
ValidateRustWorkflowContract();
ValidateNuGetPublishContract();
ValidateNuGetCompositeActionsContract();
ValidatePrivateNuGetCredentialContract();
ValidatePrivateSubmoduleCheckoutContract();
ValidateNuGetPackSymbolContract();
ValidateCoverageReportContract();
ValidateDotNetToolRollForwardContract();
await ValidateDotNetTestPlatformInvocationContractAsync();
ValidateGeneratedCodeContract();
ValidateWorkflowLintContract();
ValidateOpenVikingDocsContract();
ValidatePlatformSelftestContract();
ValidateLintToolchainVersionContract();
ValidateReleaseBackpropagationContract();
ValidateStateChangingWorkflowConcurrencyContract();
ValidateRepositoryMainValidationConcurrencyContract();
ValidateDotNetJetBrainsContract();
ValidatePlatformActionSourceContext();
ValidateSplitVerificationWorkflowsContract();
ValidateAspireAppHostInputContract();
ValidateAspireDeployContract();
ValidateRepositoryPipelineContract();
ValidateLocalActContract();
await ValidateDotNetActionFileScriptsAnalyzerCleanAsync();
await ValidateGeneratedWorkflowDocsAsync();
await RunActionlintWhenAvailableAsync();

if (failures.Count > 0)
{
    Console.Error.WriteLine($"Workflow validation failed with {failures.Count} issue(s).");
    return 1;
}

Console.WriteLine("Workflow validation passed.");
return 0;

void ValidateWorkflowInputSchemas()
{
    var schemaRoot = Path.Combine(repoRoot, "schemas", "workflow-inputs");
    if (!Directory.Exists(schemaRoot))
    {
        return;
    }

    foreach (var schema in Directory.EnumerateFiles(schemaRoot, "wf-*.schema.json").Order(StringComparer.Ordinal))
    {
        var workflowName = Path.GetFileName(schema).Replace(".schema.json", ".yml", StringComparison.Ordinal);
        var workflowPath = Path.Combine(repoRoot, ".github", "workflows", workflowName);
        if (!File.Exists(workflowPath))
        {
            AddFailure($"{schema}: workflow input schema must have matching public workflow {workflowPath}.");
        }
    }
}

void ValidateArtifactUploadDebugExclusions()
{
    var workflowRoot = Path.Combine(repoRoot, ".github", "workflows");
    if (!Directory.Exists(workflowRoot))
    {
        return;
    }

    foreach (var workflowPath in Directory.EnumerateFiles(workflowRoot, "wf-*.yml").Order(StringComparer.Ordinal))
    {
        var workflowText = File.ReadAllText(workflowPath);
        if (!ContainsActionRef(workflowText, "actions/upload-artifact"))
        {
            continue;
        }

        if (Regex.IsMatch(workflowText, @"(?m)^\s+path:\s+artifacts\s*$"))
        {
            AddFailure($"{workflowPath}: whole-artifacts uploads must exclude artifacts/**/bin/** and artifacts/**/obj/** unless runner.debug is enabled.");
        }

        var uploadsWholeArtifacts = Regex.IsMatch(workflowText, @"(?ms)uses:\s+actions/upload-artifact@v\d+.*?path:\s+\|\s*\r?\n\s+artifacts\s*(?:\r?\n|$)");
        if (uploadsWholeArtifacts
            && (!workflowText.Contains("runner.debug != '1' && '!artifacts/**/bin/**'", StringComparison.Ordinal)
                || !workflowText.Contains("runner.debug != '1' && '!artifacts/**/obj/**'", StringComparison.Ordinal)))
        {
            AddFailure($"{workflowPath}: whole-artifacts uploads must keep debug-only bin/obj exclusions.");
        }
    }
}

// Artifact storage limits must never decide whether a build passes (ARK-693, docs/artifacts.md).
// Every upload is best-effort (continue-on-error: true) and gated by upload-diagnostics, except the
// uploads another job downloads, which are listed here and must keep failing the job.
void ValidateArtifactUploadBestEffortContract()
{
    var workflowRoot = Path.Combine(repoRoot, ".github", "workflows");
    if (!Directory.Exists(workflowRoot))
    {
        return;
    }

    // workflow file -> step name prefix of an upload that a later job downloads.
    var requiredUploads = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["wf-publish-nuget.yml"] = "Upload package artifacts @ ${{ steps.package-artifact.outputs.name }}",
    };

    foreach (var workflowPath in Directory.EnumerateFiles(workflowRoot, "wf-*.yml").Order(StringComparer.Ordinal))
    {
        var workflowName = Path.GetFileName(workflowPath);
        var lines = File.ReadAllLines(workflowPath);
        var hasBestEffortUpload = false;

        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].TrimStart().StartsWith("uses: actions/upload-artifact@", StringComparison.Ordinal))
            {
                continue;
            }

            // Collect the step's own keys: walk back to its "- name:" line and forward to the next step.
            var start = index;
            while (start > 0 && !lines[start].TrimStart().StartsWith("- ", StringComparison.Ordinal))
            {
                start--;
            }

            var end = index + 1;
            while (end < lines.Length && !lines[end].TrimStart().StartsWith("- ", StringComparison.Ordinal) && !Regex.IsMatch(lines[end], @"^  \S"))
            {
                end++;
            }

            var step = lines[start..end];
            var stepName = step[0].Trim().Replace("- name: ", "", StringComparison.Ordinal);
            var continueOnError = step.Any(line => Regex.IsMatch(line, @"^\s+continue-on-error:\s+true\s*$"));
            var gated = step.Any(line => line.TrimStart().StartsWith("if:", StringComparison.Ordinal)
                && line.Contains("inputs.upload-diagnostics", StringComparison.Ordinal));

            if (requiredUploads.TryGetValue(workflowName, out var requiredStep) && stepName.StartsWith(requiredStep, StringComparison.Ordinal))
            {
                if (continueOnError || gated)
                {
                    AddFailure($"{workflowPath}:{index + 1}: required upload '{stepName}' is downloaded by another job and must not set continue-on-error or depend on upload-diagnostics.");
                }

                continue;
            }

            hasBestEffortUpload = true;
            if (!continueOnError)
            {
                AddFailure($"{workflowPath}:{index + 1}: upload '{stepName}' must set 'continue-on-error: true' so an artifact storage failure never fails the job; list it as required only when another job downloads it.");
            }

            if (!gated)
            {
                AddFailure($"{workflowPath}:{index + 1}: upload '{stepName}' must be gated with 'if: ${{{{ always() && inputs.upload-diagnostics }}}}'.");
            }
        }

        if (!hasBestEffortUpload)
        {
            continue;
        }

        var uploadDiagnostics = ReadWorkflowInputs(workflowPath).GetValueOrDefault("upload-diagnostics");
        if (uploadDiagnostics is null || !string.Equals(NormalizeWorkflowDefault(uploadDiagnostics), "boolean:true", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: workflows with best-effort uploads must expose boolean upload-diagnostics defaulting to true.");
        }
    }
}

void ValidateWorkflowCatalogDiagrams()
{
    var workflowRoot = Path.Combine(repoRoot, ".github", "workflows");
    var catalogPath = Path.Combine(repoRoot, "docs", "workflow-catalog.md");

    if (!Directory.Exists(workflowRoot))
    {
        AddFailure($"{workflowRoot}: workflow directory is required for catalog diagram validation.");
        return;
    }

    if (!File.Exists(catalogPath))
    {
        AddFailure($"{catalogPath}: workflow catalog is required.");
        return;
    }

    var publicWorkflows = Directory.EnumerateFiles(workflowRoot, "wf-*.yml")
        .Select(Path.GetFileName)
        .Where(name => name is not null)
        .Select(name => name!)
        .Order(StringComparer.Ordinal)
        .ToArray();

    var expected = publicWorkflows.ToHashSet(StringComparer.Ordinal);
    var diagramCounts = publicWorkflows.ToDictionary(name => name, _ => 0, StringComparer.Ordinal);
    var catalogText = File.ReadAllText(catalogPath);
    var sectionHeadings = Regex.Matches(catalogText, @"(?m)^##\s+(?<title>.+?)\s*$")
        .Cast<Match>()
        .ToArray();

    for (var index = 0; index < sectionHeadings.Length; index++)
    {
        var heading = sectionHeadings[index];
        var nextStart = index + 1 < sectionHeadings.Length ? sectionHeadings[index + 1].Index : catalogText.Length;
        var sectionText = catalogText[heading.Index..nextStart];
        var mermaidCount = Regex.Matches(sectionText, @"(?m)^```mermaid\s*$").Count;
        if (mermaidCount == 0)
        {
            continue;
        }

        var workflowNames = Regex.Matches(sectionText, @"wf-[A-Za-z0-9-]+\.yml")
            .Select(match => match.Value)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        if (workflowNames.Length != 1)
        {
            AddFailure($"{catalogPath}: section '{heading.Groups["title"].Value}' has {mermaidCount} Mermaid diagram(s) but references {workflowNames.Length} public workflow name(s): {string.Join(", ", workflowNames)}.");
            continue;
        }

        var workflowName = workflowNames[0];
        if (!expected.Contains(workflowName))
        {
            AddFailure($"{catalogPath}: section '{heading.Groups["title"].Value}' documents stale workflow {workflowName}.");
            continue;
        }

        diagramCounts[workflowName] += mermaidCount;
    }

    foreach (var workflowName in publicWorkflows)
    {
        var count = diagramCounts[workflowName];
        if (count == 0)
        {
            AddFailure($"{catalogPath}: missing Mermaid diagram for public workflow {workflowName}.");
        }
        else if (count > 1)
        {
            AddFailure($"{catalogPath}: public workflow {workflowName} must have exactly one Mermaid diagram, found {count}.");
        }
    }
}

void ValidateWorkflows()
{
    var workflowRoot = Path.Combine(repoRoot, ".github", "workflows");
    if (!Directory.Exists(workflowRoot))
    {
        Console.WriteLine("No workflow YAML files yet.");
        return;
    }

    var workflowFiles = Directory.EnumerateFiles(workflowRoot)
        .Where(IsYamlFile)
        .Order(StringComparer.Ordinal)
        .ToArray();

    if (workflowFiles.Length == 0)
    {
        Console.WriteLine("No workflow YAML files yet.");
        return;
    }

    foreach (var file in workflowFiles)
    {
        var text = File.ReadAllText(file);
        var lines = File.ReadAllLines(file);
        var fileName = Path.GetFileName(file);

        if (fileName.StartsWith("wf-", StringComparison.Ordinal))
        {
            if (!Regex.IsMatch(text, @"(?m)^\s*workflow_call:\s*$"))
            {
                AddFailure($"{file}: public workflow files named wf-* must expose on.workflow_call.");
            }

            var schemaName = Path.ChangeExtension(fileName, ".schema.json");
            var schemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", schemaName);
            if (!File.Exists(schemaPath))
            {
                AddFailure($"{file}: missing schema {schemaPath}.");
            }
        }

        if (!Regex.IsMatch(text, @"(?m)^permissions:\s*\{\}\s*$"))
        {
            AddFailure($"{file}: top-level permissions must be exactly 'permissions: {{}}'.");
        }

        if (Regex.IsMatch(text, @"(?m)^\s*pull_request_target:\s*$"))
        {
            AddFailure($"{file}: pull_request_target is not allowed in platform workflows.");
        }

        ValidateUsesReferences(file, lines);
        ValidateCacheOptOutContract(file, text, lines, isWorkflow: true);
    }
}

void ValidateRunnerSelectionInputContract()
{
    const string EffectiveRunsOnJsonExpression = "${{ fromJSON(inputs.runs-on-json || format('[{0}]', toJSON(inputs.runs-on || 'ubuntu-latest'))) }}";
    var workflowRoot = Path.Combine(repoRoot, ".github", "workflows");
    if (!Directory.Exists(workflowRoot))
    {
        return;
    }

    foreach (var workflowPath in Directory.EnumerateFiles(workflowRoot, "wf-*.yml").Order(StringComparer.Ordinal))
    {
        var workflowText = File.ReadAllText(workflowPath);
        var workflowInputs = ReadWorkflowInputs(workflowPath);
        foreach (var runnerInput in new[] { "runs-on", "runs-on-json", "runs-on-self-hosted" })
        {
            if (!workflowInputs.ContainsKey(runnerInput))
            {
                AddFailure($"{workflowPath}: public workflows must expose {runnerInput} input.");
            }
        }

        if (!workflowText.Contains($"runs-on: {EffectiveRunsOnJsonExpression}", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: job runs-on must collapse runs-on into runs-on-json with '{EffectiveRunsOnJsonExpression}'.");
        }

        if (!workflowText.Contains("inputs.runs-on-json || format('[{0}]', toJSON(inputs.runs-on || 'ubuntu-latest'))", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: workflow diagnostics must record the effective runner JSON selection.");
        }
    }
}

void ValidateCompositeActions()
{
    var actionRoot = Path.Combine(repoRoot, ".github", "actions");
    if (!Directory.Exists(actionRoot))
    {
        return;
    }

    foreach (var file in Directory.EnumerateFiles(actionRoot, "*", SearchOption.AllDirectories)
                 .Where(path => string.Equals(Path.GetFileName(path), "action.yml", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(Path.GetFileName(path), "action.yaml", StringComparison.OrdinalIgnoreCase))
                 .Order(StringComparer.Ordinal))
    {
        var text = File.ReadAllText(file);
        var lines = File.ReadAllLines(file);

        if (!Regex.IsMatch(text, @"(?m)^name:\s*.+")
            || !Regex.IsMatch(text, @"(?m)^description:\s*.+")
            || !Regex.IsMatch(text, @"(?m)^\s*using:\s*composite\s*$"))
        {
            AddFailure($"{file}: composite action must declare name, description, and runs.using: composite.");
        }

        for (var index = 0; index < lines.Length; index++)
        {
            if (!Regex.IsMatch(lines[index], @"^\s*run:\s*"))
            {
                continue;
            }

            var stepStart = index;
            while (stepStart > 0 && !Regex.IsMatch(lines[stepStart], @"^\s*-\s+name:\s*"))
            {
                stepStart--;
            }

            var stepEnd = lines.Length - 1;
            for (var lookAhead = index + 1; lookAhead < lines.Length; lookAhead++)
            {
                if (Regex.IsMatch(lines[lookAhead], @"^\s*-\s+name:\s*"))
                {
                    stepEnd = lookAhead - 1;
                    break;
                }
            }

            var hasShell = lines[stepStart..(stepEnd + 1)].Any(line => Regex.IsMatch(line, @"^\s*shell:\s*"));
            if (!hasShell)
            {
                AddFailure($"{file}:{index + 1}: composite run step must declare shell.");
            }
        }

        ValidateUsesReferences(file, lines);
        ValidateCacheOptOutContract(file, text, lines, isWorkflow: false);
    }
}

void ValidateContainerPublishContract()
{
    foreach (var oldWorkflowName in new[] { "wf-build-container.yml", "wf-publish-container.yml" })
    {
        var oldWorkflowPath = Path.Combine(repoRoot, ".github", "workflows", oldWorkflowName);
        if (File.Exists(oldWorkflowPath))
        {
            AddFailure($"{oldWorkflowPath}: .NET container publishing uses wf-publish-container-dotnet.yml.");
        }
    }

    var oldSchemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", "wf-publish-container.schema.json");
    if (File.Exists(oldSchemaPath))
    {
        AddFailure($"{oldSchemaPath}: .NET container publishing schema must be wf-publish-container-dotnet.schema.json.");
    }

    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-publish-container-dotnet.yml");
    var verifyWorkflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-verify-publish-container-dotnet.yml");
    var schemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", "wf-publish-container-dotnet.schema.json");
    var actionPath = Path.Combine(repoRoot, ".github", "actions", "dotnet-setversion", "action.yml");

    if (!File.Exists(workflowPath))
    {
        AddFailure($"{workflowPath}: publish container workflow is required.");
    }
    else
    {
        var workflowText = File.ReadAllText(workflowPath);

        if (!Regex.IsMatch(workflowText, @"(?m)^name:\s*wf-publish-container-dotnet\s*$"))
        {
            AddFailure($"{workflowPath}: workflow name must be wf-publish-container-dotnet.");
        }

        foreach (var forbiddenInput in new[]
                 {
                      "latest-on-stable",
                      "push",
                      "dry-run",
                     "dotnet-setversion",
                     "dotnet-version",
                     "dotnet-global-json-file",
                     "dotnet-setversion-working-directory",
                     "dotnet-setversion-recursive",
                     "dotnet-setversion-project",
                     "dotnet-setversion-tool-version"
                 })
        {
            if (WorkflowDefinesInput(workflowPath, forbiddenInput))
            {
                AddFailure($"{workflowPath}: .NET container publish workflow must not expose stale input {forbiddenInput}.");
            }
        }

        if (!workflowText.Contains("uses: ./.ci/arkanis-ci/.github/actions/dotnet-setversion", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: .NET container publish workflow must stamp projects with dotnet-setversion before Docker Buildx.");
        }

        if (!Regex.IsMatch(workflowText, @"(?m)^\s*environment:\s*\$\{\{\s*inputs\.environment-name\s*\}\}\s*$"))
        {
            AddFailure($"{workflowPath}: .NET container publish workflow must bind the publish job to inputs.environment-name.");
        }

        if (!workflowText.Contains("push: true", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: .NET container publish workflow must always push; use wf-verify-publish-container-dotnet.yml for build-only verification.");
        }

        if (workflowText.Contains("LATEST_ON_STABLE", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: latest-on-stable tag path must be removed; use channel-latest or extra-tags.");
        }
    }

    ValidateContainerBuildCacheContract(workflowPath);
    ValidateContainerBuildCacheContract(verifyWorkflowPath);

    if (!File.Exists(schemaPath))
    {
        AddFailure($"{schemaPath}: publish container workflow schema is required.");
    }

    if (!File.Exists(actionPath))
    {
        AddFailure($"{actionPath}: dotnet-setversion composite action is required.");
    }
    else
    {
        foreach (var requiredInput in new[] { "version", "working-directory", "recursive", "tool-version" })
        {
            if (!ActionDefinesInput(actionPath, requiredInput))
            {
                AddFailure($"{actionPath}: dotnet-setversion action must expose {requiredInput} input.");
            }
        }
    }
}

// Generic container pair (ADR-0009): the .NET pair's Buildx, tag, and cache behaviour without any
// language stamping, so any Dockerfile repository can publish. The release version reaches the
// image only through the version-build-arg Docker build argument.
void ValidateGenericContainerPublishContract()
{
    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-publish-container-generic.yml");
    var verifyWorkflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-verify-publish-container-generic.yml");

    foreach (var (path, expectedName, push) in new[]
             {
                 (workflowPath, "wf-publish-container-generic", "push: true"),
                 (verifyWorkflowPath, "wf-verify-publish-container-generic", "push: false"),
             })
    {
        if (!File.Exists(path))
        {
            AddFailure($"{path}: generic container workflow is required.");
            continue;
        }

        var text = File.ReadAllText(path);
        if (!Regex.IsMatch(text, $@"(?m)^name:\s*{Regex.Escape(expectedName)}\s*$"))
        {
            AddFailure($"{path}: workflow name must be {expectedName}.");
        }

        foreach (var forbidden in new[] { "dotnet-setversion", "setup-nuget-auth", "NUGET_AUTH_JSON", "csproj", ".ci/arkanis-ci" })
        {
            if (text.Contains(forbidden, StringComparison.Ordinal))
            {
                AddFailure($"{path}: generic container workflow must not depend on .NET stamping or NuGet credentials ({forbidden}).");
            }
        }

        if (!text.Contains(push, StringComparison.Ordinal))
        {
            AddFailure($"{path}: generic container workflow must build with '{push}'.");
        }

        var versionBuildArg = ReadWorkflowInputs(path).GetValueOrDefault("version-build-arg");
        if (versionBuildArg is null || !string.Equals(NormalizeWorkflowDefault(versionBuildArg), "string:VERSION", StringComparison.Ordinal))
        {
            AddFailure($"{path}: generic container workflow must expose version-build-arg defaulting to VERSION.");
        }

        if (!text.Contains("printf '%s=%s\\n' \"$VERSION_BUILD_ARG\" \"$VERSION\"", StringComparison.Ordinal))
        {
            AddFailure($"{path}: generic container workflow must pass the release version through version-build-arg.");
        }

        ValidateContainerBuildCacheContract(path);
    }

    if (File.Exists(workflowPath))
    {
        var text = File.ReadAllText(workflowPath);
        if (!Regex.IsMatch(text, @"(?m)^\s*environment:\s*\$\{\{\s*inputs\.environment-name\s*\}\}\s*$"))
        {
            AddFailure($"{workflowPath}: generic container publish job must bind inputs.environment-name.");
        }

        foreach (var forbidden in new[] { "id-token: write", "attestations: write" })
        {
            if (text.Contains(forbidden, StringComparison.Ordinal))
            {
                AddFailure($"{workflowPath}: buildx provenance and SBOM need no {forbidden}; keep the publish job least-privilege.");
            }
        }
    }
}

// Rust workflows (ADR-0009): toolchain from the caller's rust-toolchain.toml, clippy always denies
// warnings, tools come from prebuilt binaries only, and the Rust build cache honours enable-cache.
void ValidateRustWorkflowContract()
{
    foreach (var workflowName in new[] { "wf-rust-check.yml", "wf-rust-test.yml" })
    {
        var path = Path.Combine(repoRoot, ".github", "workflows", workflowName);
        if (!File.Exists(path))
        {
            AddFailure($"{path}: Rust workflow is required.");
            continue;
        }

        var text = File.ReadAllText(path);
        var lines = File.ReadAllLines(path);

        if (!text.Contains("uses: actions-rust-lang/setup-rust-toolchain@", StringComparison.Ordinal)
            || !text.Contains("rust-src-dir: ${{ inputs.working-directory }}", StringComparison.Ordinal)
            || !text.Contains("cache: false", StringComparison.Ordinal))
        {
            AddFailure($"{path}: Rust workflows must install the caller's rust-toolchain.toml with setup-rust-toolchain (rust-src-dir from working-directory, its own cache off).");
        }

        if (!text.Contains("rust-toolchain.toml (or rust-toolchain) is required", StringComparison.Ordinal))
        {
            AddFailure($"{path}: Rust workflows must fail when the caller has no toolchain file instead of falling back to stable.");
        }

        if (Regex.IsMatch(text, @"(?m)^\s*[^#\n]*\bcargo install\b"))
        {
            AddFailure($"{path}: Rust workflows must not compile tools with cargo install; use prebuilt binaries.");
        }

        var installActionCount = Regex.Matches(text, @"uses: taiki-e/install-action@").Count;
        var noFallbackCount = Regex.Matches(text, @"(?m)^\s+fallback: none\s*$").Count;
        if (installActionCount == 0 || installActionCount != noFallbackCount)
        {
            AddFailure($"{path}: every taiki-e/install-action step must set 'fallback: none' so tools are never compiled from source.");
        }

        if (text.Contains("cargo binstall", StringComparison.Ordinal)
            && !text.Contains("--disable-strategies compile", StringComparison.Ordinal))
        {
            AddFailure($"{path}: cargo binstall must disable the compile strategy.");
        }

        var enableCache = ReadWorkflowInputs(path).GetValueOrDefault("enable-cache");
        if (enableCache is null || !string.Equals(NormalizeWorkflowDefault(enableCache), "boolean:true", StringComparison.Ordinal))
        {
            AddFailure($"{path}: Rust workflows must expose boolean enable-cache defaulting to true.");
        }

        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].Contains("uses: Swatinem/rust-cache@", StringComparison.Ordinal))
            {
                continue;
            }

            if (index == 0 || !lines[index - 1].Contains("if: inputs.enable-cache", StringComparison.Ordinal))
            {
                AddFailure($"{path}:{index + 1}: Swatinem/rust-cache step must be gated with 'if: inputs.enable-cache'.");
            }
        }
    }

    var checkPath = Path.Combine(repoRoot, ".github", "workflows", "wf-rust-check.yml");
    if (File.Exists(checkPath))
    {
        var text = File.ReadAllText(checkPath);
        if (!text.Contains("cargo clippy \"${clippy_args[@]}\" -- -D warnings", StringComparison.Ordinal))
        {
            AddFailure($"{checkPath}: clippy must always run with -D warnings after the caller arguments.");
        }

        if (!Regex.IsMatch(text, @"(?m)^    if: inputs\.sqlx-prepare-check\s*$"))
        {
            AddFailure($"{checkPath}: the sqlx job (and its Postgres container) must only run when sqlx-prepare-check is true.");
        }

        // Job and service containers fail on runners that are themselves containers on the host
        // Docker daemon (daedalus, ARK-693): the sqlx job starts Postgres with docker run instead.
        if (Regex.IsMatch(text, @"(?m)^    (container|services):"))
        {
            AddFailure($"{checkPath}: Rust check jobs must not use a job container or services; start Postgres with docker run on the runner.");
        }

        foreach (var requiredToken in new[] { "docker run -d --rm --name \"$container\"", "/.dockerenv", "pg_isready -h 127.0.0.1", "docker rm -f \"$CONTAINER\"" })
        {
            if (!text.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{checkPath}: the sqlx job must contain '{requiredToken}' (docker run Postgres, bridge gateway inside containers, TCP readiness probe, always-run cleanup).");
            }
        }
    }
}

void ValidateDotNetJetBrainsContract()
{
    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-dotnet-format.yml");
    var actionPath = Path.Combine(repoRoot, ".github", "actions", "dotnet-jetbrains-cleanupcode", "action.yml");
    var actionScriptPath = Path.Combine(repoRoot, ".github", "actions", "dotnet-jetbrains-cleanupcode", "run-cleanupcode.cs");

    if (!File.Exists(workflowPath))
    {
        AddFailure($"{workflowPath}: .NET format workflow is required.");
    }
    else
    {
        var workflowText = File.ReadAllText(workflowPath);
        if (!workflowText.Contains("uses: ./.ci/arkanis-ci/.github/actions/dotnet-jetbrains-cleanupcode", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: .NET format workflow must use dotnet-jetbrains-cleanupcode action.");
        }

        if (!workflowText.Contains("uses: ./.ci/arkanis-ci/.github/actions/setup-dotnet", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: .NET format workflow must use setup-dotnet before cleanup verification.");
        }

        if (!WorkflowDefinesInput(workflowPath, "run-dotnet-format"))
        {
            AddFailure($"{workflowPath}: .NET format workflow must expose run-dotnet-format for optional dotnet format.");
        }
    }

    if (!File.Exists(actionPath))
    {
        AddFailure($"{actionPath}: dotnet-jetbrains-cleanupcode composite action is required.");
    }
    else
    {
        var actionText = File.ReadAllText(actionPath);
        foreach (var requiredInput in new[] { "solution", "profile", "exclude", "fail-on-diff", "restore-tools" })
        {
            if (!ActionDefinesInput(actionPath, requiredInput))
            {
                AddFailure($"{actionPath}: dotnet-jetbrains-cleanupcode action must expose {requiredInput} input.");
            }
        }

        if (!actionText.Contains("dotnet run --file", StringComparison.Ordinal))
        {
            AddFailure($"{actionPath}: dotnet-jetbrains-cleanupcode action must delegate command logic to a .NET file script.");
        }
    }

    if (!File.Exists(actionScriptPath))
    {
        AddFailure($"{actionScriptPath}: dotnet-jetbrains-cleanupcode .NET file script is required.");
    }
    else
    {
        var actionScriptText = File.ReadAllText(actionScriptPath);
        foreach (var requiredToken in new[] { "#:package CliWrap@", "cleanupcode", "git", "diff", "Applied changes", "::group::Applied CleanupCode changes" })
        {
            if (!actionScriptText.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{actionScriptPath}: dotnet-jetbrains-cleanupcode script must contain {requiredToken}.");
            }
        }
    }
}

/// <summary>
/// Rejects <c>--allow-roll-forward</c> in .NET tool installs anywhere in actions or workflows.
/// </summary>
/// <remarks>
/// The flag rewrites the installed tool's own runtimeconfig <c>rollForward</c> policy. It broke
/// ReportGenerator (legacy roll-forward settings) and JetBrains CleanupCode, where <c>Major</c> plus a
/// four-part framework version started a net10.0 tool on an installed 8.0 runtime (ARK-745).
/// Comment lines are skipped so the reason can be documented next to an install.
/// </remarks>
void ValidateDotNetToolRollForwardContract()
{
    string[] extensions = [".yml", ".yaml", ".cs", ".sh", ".ps1"];
    foreach (var root in new[] { Path.Combine(repoRoot, ".github", "actions"), Path.Combine(repoRoot, ".github", "workflows") })
    {
        if (!Directory.Exists(root))
        {
            continue;
        }

        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                     .Where(path => extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                     .Order(StringComparer.Ordinal))
        {
            var lines = File.ReadAllLines(file);
            for (var index = 0; index < lines.Length; index++)
            {
                var trimmed = lines[index].TrimStart();
                if (trimmed.StartsWith('#') || trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith('*'))
                {
                    continue;
                }

                if (lines[index].Contains("--allow-roll-forward", StringComparison.Ordinal))
                {
                    AddFailure($"{file}:{index + 1}: do not install .NET tools with --allow-roll-forward; it rewrites the tool's rollForward policy (ARK-745). Set up a runtime the tool targets instead.");
                }
            }
        }
    }

    // dotnet-setversion ships no build newer than net10.0 and sets no rollForward, so its actions
    // must set up a 10.0 tool runtime next to the caller's SDK. Without it, a caller on a newer
    // major gets "You must install or update .NET" on a runner with no preinstalled 10.0 (ARK-745).
    foreach (var (relativePath, token) in new[]
             {
                 (".github/actions/dotnet-setversion/action.yml", "          10.0.x\n          ${{ inputs.dotnet-version }}"),
                 (".github/actions/dotnet-pack-nuget/action.yml", "          ${{ inputs.dotnet-setversion == 'true' && '10.0.x' || '' }}\n          ${{ inputs.dotnet-version }}")
             })
    {
        var actionPath = Path.Combine(repoRoot, relativePath);
        if (File.Exists(actionPath) && !File.ReadAllText(actionPath).ReplaceLineEndings("\n").Contains(token, StringComparison.Ordinal))
        {
            AddFailure($"{actionPath}: setup-dotnet must list the 10.0.x dotnet-setversion tool runtime next to the caller's dotnet-version (ARK-745).");
        }
    }
}

void ValidateDotNetActionFileScriptBuildIsolation()
{
    var actionsRoot = Path.Combine(repoRoot, ".github", "actions");
    if (!Directory.Exists(actionsRoot))
    {
        return;
    }

    foreach (var actionPath in Directory.EnumerateFiles(actionsRoot, "action.yml", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
        var actionText = File.ReadAllText(actionPath);
        if (!actionText.Contains("dotnet run --file", StringComparison.Ordinal))
        {
            continue;
        }

        var buildPropsPath = Path.Combine(Path.GetDirectoryName(actionPath)!, "Directory.Build.props");
        if (!File.Exists(buildPropsPath))
        {
            AddFailure($"{buildPropsPath}: .NET file-script actions must isolate from caller Directory.Build.props.");
            continue;
        }

        var buildPropsText = File.ReadAllText(buildPropsPath);
        if (!buildPropsText.Contains("<ImportDirectoryBuildTargets>false</ImportDirectoryBuildTargets>", StringComparison.Ordinal))
        {
            AddFailure($"{buildPropsPath}: .NET file-script actions must disable caller Directory.Build.targets import.");
        }
    }
}

async Task ValidateDotNetActionFileScriptsAnalyzerCleanAsync()
{
    var dotnet = FindExecutableOnPath("dotnet");
    if (dotnet is null)
    {
        AddFailure("dotnet executable is required to analyzer-check .NET action file scripts.");
        return;
    }

    var actionsRoot = Path.Combine(repoRoot, ".github", "actions");
    if (!Directory.Exists(actionsRoot))
    {
        return;
    }

    foreach (var scriptPath in Directory.EnumerateFiles(actionsRoot, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "arkanis-ci-file-script-analyzers", Guid.NewGuid().ToString("N"));
        var relativeScriptPath = Path.GetRelativePath(actionsRoot, scriptPath);
        var copiedScriptPath = Path.Combine(tempRoot, ".ci", "arkanis-ci", ".github", "actions", relativeScriptPath);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(copiedScriptPath)!);
            File.Copy(scriptPath, copiedScriptPath);
            File.WriteAllText(
                Path.Combine(tempRoot, ".editorconfig"),
                """
                root = true

                [*.cs]
                dotnet_diagnostic.CA1305.severity = error
                """);

            var result = await Cli.Wrap(dotnet)
                .WithArguments(["run", "--file", copiedScriptPath, "--no-launch-profile"])
                .WithWorkingDirectory(tempRoot)
                .WithEnvironmentVariables(new Dictionary<string, string?>
                {
                    ["GITHUB_WORKSPACE"] = string.Empty,
                    ["RUNNER_TEMP"] = string.Empty,
                    ["GITHUB_OUTPUT"] = string.Empty,
                    ["GITHUB_STEP_SUMMARY"] = string.Empty
                })
                .WithValidation(CommandResultValidation.None)
                .ExecuteBufferedAsync();

            var output = result.StandardOutput + result.StandardError;
            if (Regex.IsMatch(output, @"\berror\s+(CA|CS)\d{4}\b", RegexOptions.CultureInvariant)
                || output.Contains("The build failed.", StringComparison.Ordinal))
            {
                AddFailure($"{scriptPath}: .NET action file scripts must compile when downstream repositories enable CA1305. {FirstCompilerDiagnostic(output)}");
            }
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}

static string FirstCompilerDiagnostic(string output)
{
    foreach (var line in output.ReplaceLineEndings("\n").Split('\n'))
    {
        if (Regex.IsMatch(line, @"\berror\s+(CA|CS)\d{4}\b", RegexOptions.CultureInvariant))
        {
            return line.Trim();
        }
    }

    return output.ReplaceLineEndings(" ").Trim();
}

void ValidatePlatformActionSourceContext()
{
    var workflowRoot = Path.Combine(repoRoot, ".github", "workflows");
    if (!Directory.Exists(workflowRoot))
    {
        return;
    }

    foreach (var workflowPath in Directory.EnumerateFiles(workflowRoot, "wf-*.yml").Order(StringComparer.Ordinal))
    {
        var workflowText = File.ReadAllText(workflowPath);
        if (!workflowText.Contains(".ci/arkanis-ci/.github/actions/", StringComparison.Ordinal))
        {
            continue;
        }

        if (workflowText.Contains("${{ github.workflow_ref", StringComparison.Ordinal)
            || workflowText.Contains("${{ github.workflow_sha", StringComparison.Ordinal)
            || workflowText.Contains("${{ job.workflow_ref", StringComparison.Ordinal)
            || workflowText.Contains("${{ job.workflow_sha", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: platform action source checkout must use the actionlint-compatible fromJSON(toJSON(job)) form, not direct workflow metadata properties.");
        }

        if (!workflowText.Contains("fromJSON(toJSON(job)).workflow_repository", StringComparison.Ordinal)
            || !workflowText.Contains("fromJSON(toJSON(job)).workflow_sha", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: platform action source checkout must resolve repository/ref from job workflow_repository and workflow_sha metadata.");
        }

        const string ActionlintReason = "fromJSON(toJSON(job)) is only there because our pinned actionlint:1.7.12 does not know the newer documented job.workflow_ref / job.workflow_sha fields.";
        if (!workflowText.Contains(ActionlintReason, StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: platform action source checkout must document why fromJSON(toJSON(job)) is used.");
        }

        var reasonCount = Regex.Matches(workflowText, Regex.Escape(ActionlintReason)).Count;
        var repositoryCount = Regex.Matches(workflowText, @"(?m)^\s*repository:\s*\$\{\{\s*fromJSON\(toJSON\(job\)\)\.workflow_repository\s*\}\}\s*$").Count;
        var shaCount = Regex.Matches(workflowText, @"(?m)^\s*ref:\s*\$\{\{\s*fromJSON\(toJSON\(job\)\)\.workflow_sha\s*\}\}\s*$").Count;
        if (reasonCount != repositoryCount || reasonCount != shaCount)
        {
            AddFailure($"{workflowPath}: each platform action source checkout must document the actionlint fromJSON(toJSON(job)) rationale at the checkout site.");
        }

        if (workflowText.Contains("rm -rf .ci/arkanis-ci", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: platform action checkout must remain available for GitHub Actions post-job cleanup; do not remove .ci/arkanis-ci during the job.");
        }
    }
}

void ValidateContainerBuildCacheContract(string workflowPath)
{
    if (!File.Exists(workflowPath))
    {
        return;
    }

    var workflowText = File.ReadAllText(workflowPath);
    var enableCacheInput = ReadWorkflowInputs(workflowPath).GetValueOrDefault("enable-cache");
    if (enableCacheInput is null)
    {
        AddFailure($"{workflowPath}: container workflow must expose enable-cache for generated BuildKit cache fallback.");
    }
    else if (!string.Equals(NormalizeWorkflowDefault(enableCacheInput), "boolean:true", StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: container workflow enable-cache must default to true.");
    }

    foreach (var requiredToken in new[]
             {
                 "id: build-cache",
                 "type=gha,scope=${scope}",
                 "cache-from: ${{ steps.build-cache.outputs.cache_from }}",
                 "cache-to: ${{ steps.build-cache.outputs.cache_to }}",
                 "artifacts/meta/docker-cache.txt"
             })
    {
        if (!workflowText.Contains(requiredToken, StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: container workflow must resolve generated BuildKit cache through {requiredToken}.");
        }
    }

    foreach (var staleToken in new[]
             {
                 "cache-from: ${{ inputs.cache-from }}",
                 "cache-to: ${{ inputs.cache-to }}"
             })
    {
        if (workflowText.Contains(staleToken, StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: container workflow must pass resolved BuildKit cache outputs instead of {staleToken}.");
        }
    }
}

void ValidateWorkflowInputsMatchSchemas()
{
    var workflowRoot = Path.Combine(repoRoot, ".github", "workflows");
    var schemaRoot = Path.Combine(repoRoot, "schemas", "workflow-inputs");
    if (!Directory.Exists(workflowRoot) || !Directory.Exists(schemaRoot))
    {
        return;
    }

    foreach (var workflowPath in Directory.EnumerateFiles(workflowRoot, "wf-*.yml").Order(StringComparer.Ordinal))
    {
        var workflowName = Path.GetFileName(workflowPath);
        var schemaPath = Path.Combine(schemaRoot, Path.ChangeExtension(workflowName, ".schema.json"));
        if (!File.Exists(schemaPath))
        {
            continue;
        }

        var workflowInputs = ReadWorkflowInputs(workflowPath);
        var schemaInputs = ReadWorkflowInputSchema(schemaPath).Inputs;

        foreach (var inputName in workflowInputs.Keys.Except(schemaInputs.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            AddFailure($"{workflowPath}: workflow input {inputName} is missing from {schemaPath}.");
        }

        foreach (var inputName in schemaInputs.Keys.Except(workflowInputs.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            AddFailure($"{schemaPath}: schema input {inputName} is missing from {workflowPath}.");
        }

        foreach (var inputName in workflowInputs.Keys.Intersect(schemaInputs.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            var workflowInput = workflowInputs[inputName];
            var schemaInput = schemaInputs[inputName];
            var workflowType = NormalizeWorkflowInputType(workflowInput.Type);

            if (!InputTypesMatch(workflowType, schemaInput.Type))
            {
                AddFailure($"{workflowPath}: input {inputName} type '{workflowInput.Type ?? "unspecified"}' must match schema type '{schemaInput.Type}'.");
            }

            if (workflowInput.Required != schemaInput.Required)
            {
                AddFailure($"{workflowPath}: input {inputName} required={workflowInput.Required.ToString().ToLowerInvariant()} must match schema required={schemaInput.Required.ToString().ToLowerInvariant()}.");
            }

            if (workflowInput.HasDefault != schemaInput.HasDefault)
            {
                AddFailure($"{workflowPath}: input {inputName} default presence must match {schemaPath}.");
                continue;
            }

            if (workflowInput.HasDefault
                && !string.Equals(NormalizeWorkflowDefault(workflowInput), schemaInput.DefaultValue, StringComparison.Ordinal))
            {
                AddFailure($"{workflowPath}: input {inputName} default '{FormatDisplayDefault(workflowInput.Default)}' must match schema default '{schemaInput.DisplayDefault}'.");
            }
        }
    }
}

void ValidateNuGetPublishContract()
{
    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-publish-nuget.yml");
    var schemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", "wf-publish-nuget.schema.json");

    if (!File.Exists(workflowPath))
    {
        AddFailure($"{workflowPath}: NuGet publish workflow is required.");
        return;
    }

    var workflowText = File.ReadAllText(workflowPath);

    if (!workflowText.Contains("uses: ./.ci/arkanis-ci/.github/actions/dotnet-pack-nuget", StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: NuGet publish workflow must delegate package creation to dotnet-pack-nuget.");
    }

    if (!workflowText.Contains("uses: ./.ci/arkanis-ci/.github/actions/dotnet-publish-nuget", StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: NuGet publish workflow must delegate package pushes to dotnet-publish-nuget.");
    }

    if (WorkflowDefinesInput(workflowPath, "dry-run"))
    {
        AddFailure($"{workflowPath}: NuGet publish workflow must not expose dry-run; use wf-verify-publish-nuget.yml for package verification.");
    }

    if (!Regex.IsMatch(workflowText, @"(?m)^\s*environment:\s*\$\{\{\s*inputs\.environment-name\s*\}\}\s*$"))
    {
        AddFailure($"{workflowPath}: NuGet publish workflow must bind publish jobs to inputs.environment-name.");
    }

    if (!File.Exists(schemaPath))
    {
        AddFailure($"{schemaPath}: NuGet publish workflow schema is required.");
    }
}

void ValidateNuGetCompositeActionsContract()
{
    var packActionPath = Path.Combine(repoRoot, ".github", "actions", "dotnet-pack-nuget", "action.yml");
    var publishActionPath = Path.Combine(repoRoot, ".github", "actions", "dotnet-publish-nuget", "action.yml");
    var verifyWorkflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-verify-publish-nuget.yml");

    if (!File.Exists(packActionPath))
    {
        AddFailure($"{packActionPath}: NuGet pack composite action is required for caller-owned Trusted Publishing workflows.");
    }
    else
    {
        var packActionText = File.ReadAllText(packActionPath);
        foreach (var requiredInput in new[] { "project", "version", "include-symbols", "include-source", "dotnet-setversion", "artifact-name" })
        {
            if (!ActionDefinesInput(packActionPath, requiredInput))
            {
                AddFailure($"{packActionPath}: dotnet-pack-nuget action must expose {requiredInput} input.");
            }
        }

        foreach (var requiredToken in new[] { "dotnet restore", "dotnet pack", "--include-source", "-p:SymbolPackageFormat=snupkg", "dotnet tool install dotnet-setversion" })
        {
            if (!packActionText.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{packActionPath}: dotnet-pack-nuget action must contain {requiredToken}.");
            }
        }
    }

    if (!File.Exists(publishActionPath))
    {
        AddFailure($"{publishActionPath}: NuGet publish composite action is required for caller-owned Trusted Publishing workflows.");
    }
    else
    {
        var publishActionText = File.ReadAllText(publishActionPath);
        foreach (var requiredInput in new[] { "api-key", "source", "package-directory", "skip-duplicate" })
        {
            if (!ActionDefinesInput(publishActionPath, requiredInput))
            {
                AddFailure($"{publishActionPath}: dotnet-publish-nuget action must expose {requiredInput} input.");
            }
        }

        foreach (var requiredToken in new[] { "::add-mask::", "dotnet nuget push", "--api-key", "--skip-duplicate" })
        {
            if (!publishActionText.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{publishActionPath}: dotnet-publish-nuget action must contain {requiredToken}.");
            }
        }

        if (publishActionText.Contains("NuGet/login", StringComparison.Ordinal))
        {
            AddFailure($"{publishActionPath}: dotnet-publish-nuget must consume an API key from the caller and must not request OIDC itself.");
        }
    }

    if (File.Exists(verifyWorkflowPath))
    {
        var verifyWorkflowText = File.ReadAllText(verifyWorkflowPath);
        if (!verifyWorkflowText.Contains("uses: ./.ci/arkanis-ci/.github/actions/dotnet-pack-nuget", StringComparison.Ordinal))
        {
            AddFailure($"{verifyWorkflowPath}: NuGet verification workflow must delegate package creation to dotnet-pack-nuget.");
        }
    }
}

void ValidatePrivateNuGetCredentialContract()
{
    var authActionPath = Path.Combine(repoRoot, ".github", "actions", "setup-nuget-auth", "action.yml");
    var authScriptPath = Path.Combine(repoRoot, ".github", "actions", "setup-nuget-auth", "configure-nuget-auth.cs");
    var hostRestoreWorkflows = new[]
    {
        "wf-dotnet-format.yml",
        "wf-dotnet-test.yml",
        "wf-setup-dotnet-generated-code.yml",
        "wf-verify-publish-nuget.yml",
        "wf-publish-nuget.yml",
        "wf-verify-deploy-k8s-aspire.yml",
        "wf-deploy-k8s-aspire.yml",
    };
    var containerWorkflows = new[]
    {
        "wf-verify-publish-container-dotnet.yml",
        "wf-publish-container-dotnet.yml",
    };

    if (!File.Exists(authActionPath))
    {
        AddFailure($"{authActionPath}: setup-nuget-auth composite action is required for private NuGet restore credentials.");
    }
    else
    {
        var actionText = File.ReadAllText(authActionPath);
        foreach (var requiredInput in new[] { "nuget-auth-json", "phase", "credential-mode", "op-env-file", "op-map-file", "docker-config-path", "configured-source-names" })
        {
            if (!ActionDefinesInput(authActionPath, requiredInput))
            {
                AddFailure($"{authActionPath}: setup-nuget-auth action must expose {requiredInput} input.");
            }
        }

        foreach (var requiredToken in new[] { "dotnet run --file", "configure-nuget-auth.cs", "NUGET_AUTH_JSON_INPUT", "GITHUB_TOKEN_FOR_NUGET_AUTH" })
        {
            if (!actionText.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{authActionPath}: setup-nuget-auth action must contain {requiredToken}.");
            }
        }
    }

    if (!File.Exists(authScriptPath))
    {
        AddFailure($"{authScriptPath}: setup-nuget-auth .NET file script is required.");
    }
    else
    {
        var scriptText = File.ReadAllText(authScriptPath);
        foreach (var requiredToken in new[] { "NuGetPackageSourceCredentials_", "github://actor", "github://token", "op://", "ClearTextPassword", "::add-mask::" })
        {
            if (!scriptText.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{authScriptPath}: setup-nuget-auth script must contain {requiredToken}.");
            }
        }

        if (Regex.IsMatch(scriptText, @"(?m)(^|\s)op(\.exe)?\s+", RegexOptions.CultureInvariant))
        {
            AddFailure($"{authScriptPath}: setup-nuget-auth script must not invoke the 1Password op CLI.");
        }
    }

    foreach (var workflowName in hostRestoreWorkflows)
    {
        var workflowPath = Path.Combine(repoRoot, ".github", "workflows", workflowName);
        if (!File.Exists(workflowPath))
        {
            continue;
        }

        var workflowText = File.ReadAllText(workflowPath);
        RequireWorkflowSecret(workflowPath, "NUGET_AUTH_JSON");
        RequireWorkflowSecret(workflowPath, "OP_SERVICE_ACCOUNT_TOKEN");

        if (!workflowText.Contains("GITHUB_TOKEN_FOR_NUGET_AUTH: ${{ github.token }}", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: private NuGet auth must pass github.token through GITHUB_TOKEN_FOR_NUGET_AUTH.");
        }

        if (!workflowText.Contains("NUGET_AUTH_JSON_PRESENT", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: private NuGet auth must derive a non-secret NUGET_AUTH_JSON_PRESENT flag for conditionals.");
        }

        if (!workflowText.Contains("OP_SERVICE_ACCOUNT_TOKEN_PRESENT", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: private NuGet auth must derive a non-secret OP_SERVICE_ACCOUNT_TOKEN_PRESENT flag for conditionals.");
        }

        if (Regex.IsMatch(workflowText, @"(?m)^\s*if:\s*.*secrets\.(NUGET_AUTH_JSON|OP_SERVICE_ACCOUNT_TOKEN)", RegexOptions.CultureInvariant))
        {
            AddFailure($"{workflowPath}: private NuGet auth must not reference secrets directly in if conditionals.");
        }

        if (Regex.IsMatch(workflowText, @"(?m)(^|\s)op(\.exe)?\s+", RegexOptions.CultureInvariant))
        {
            AddFailure($"{workflowPath}: workflows must not invoke the 1Password op CLI directly.");
        }
    }

    var setupDotnetActionPath = Path.Combine(repoRoot, ".github", "actions", "setup-dotnet", "action.yml");
    if (File.Exists(setupDotnetActionPath))
    {
        foreach (var requiredInput in new[] { "nuget-auth-json", "op-service-account-token" })
        {
            if (!ActionDefinesInput(setupDotnetActionPath, requiredInput))
            {
                AddFailure($"{setupDotnetActionPath}: setup-dotnet action must expose {requiredInput} input.");
            }
        }
    }

    var packActionPath = Path.Combine(repoRoot, ".github", "actions", "dotnet-pack-nuget", "action.yml");
    if (File.Exists(packActionPath))
    {
        foreach (var requiredInput in new[] { "nuget-auth-json", "op-service-account-token" })
        {
            if (!ActionDefinesInput(packActionPath, requiredInput))
            {
                AddFailure($"{packActionPath}: dotnet-pack-nuget action must expose {requiredInput} input.");
            }
        }
    }

    foreach (var workflowName in containerWorkflows)
    {
        var workflowPath = Path.Combine(repoRoot, ".github", "workflows", workflowName);
        if (!File.Exists(workflowPath))
        {
            continue;
        }

        var workflowText = File.ReadAllText(workflowPath);
        var schemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", Path.ChangeExtension(workflowName, ".schema.json"));
        RequireWorkflowSecret(workflowPath, "NUGET_AUTH_JSON");
        RequireWorkflowSecret(workflowPath, "OP_SERVICE_ACCOUNT_TOKEN");

        var nugetBuildSecretInput = ReadWorkflowInputs(workflowPath).GetValueOrDefault("nuget-build-secret");
        if (nugetBuildSecretInput is null)
        {
            AddFailure($"{workflowPath}: container workflows must expose nuget-build-secret input.");
        }
        else if (!string.Equals(NormalizeWorkflowInputType(nugetBuildSecretInput.Type), "boolean", StringComparison.Ordinal)
            || !string.Equals(NormalizeWorkflowDefault(nugetBuildSecretInput), "boolean:false", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: nuget-build-secret must be a boolean input defaulting to false.");
        }

        if (File.Exists(schemaPath))
        {
            var schema = ReadWorkflowInputSchema(schemaPath);
            if (!schema.Inputs.TryGetValue("nuget-build-secret", out var schemaInput)
                || schemaInput.Required
                || !schemaInput.HasDefault
                || !string.Equals(schemaInput.DefaultValue, "boolean:false", StringComparison.Ordinal))
            {
                AddFailure($"{schemaPath}: nuget-build-secret must be optional and default to false.");
            }
        }

        if (!ContainsActionRef(workflowText, "1password/load-secrets-action"))
        {
            AddFailure($"{workflowPath}: container private NuGet auth must contain 1password/load-secrets-action.");
        }

        foreach (var requiredToken in new[]
                 {
                     "uses: ./.ci/arkanis-ci/.github/actions/setup-nuget-auth",
                     "id: nuget-secret-files",
                     "secret-files:",
                     "secret-files: ${{ steps.nuget-secret-files.outputs.value }}",
                     "printf 'nuget_config=%s\\n' \"$NUGET_CONFIG_PATH\"",
                     "phase: cleanup",
                     "GITHUB_TOKEN_FOR_NUGET_AUTH: ${{ github.token }}",
                 })
        {
            if (!workflowText.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{workflowPath}: container private NuGet auth must contain {requiredToken}.");
            }
        }

        if (!workflowText.Contains("NUGET_AUTH_JSON_PRESENT", StringComparison.Ordinal)
            || !workflowText.Contains("OP_SERVICE_ACCOUNT_TOKEN_PRESENT", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: container private NuGet auth must derive non-secret presence flags for conditionals.");
        }

        if (Regex.IsMatch(workflowText, @"(?m)^\s*if:\s*.*secrets\.(NUGET_AUTH_JSON|OP_SERVICE_ACCOUNT_TOKEN)", RegexOptions.CultureInvariant))
        {
            AddFailure($"{workflowPath}: container private NuGet auth must not reference secrets directly in if conditionals.");
        }
    }
}

void RequireWorkflowSecret(string workflowPath, string secretName)
{
    if (!WorkflowDefinesSecret(workflowPath, secretName))
    {
        AddFailure($"{workflowPath}: workflow_call must expose optional secret {secretName}.");
    }
}

void ValidatePrivateSubmoduleCheckoutContract()
{
    // The caller checkout is the security boundary for private submodules.
    // Keep the opt-in contract identical across the shared .NET verification workflows.
    const string checkoutSubmodulesInput = "checkout-submodules";
    const string checkoutTokenExpression = "token: ${{ secrets.SUBMODULES_TOKEN || github.token }}";
    const string checkoutSubmodulesExpression = "submodules: ${{ inputs.checkout-submodules }}";
    const string invalidModeMessage = "checkout-submodules must be one of \\\"false\\\", \\\"true\\\", or \\\"recursive\\\".";
    const string checkoutFailureMessage = "Private submodule checkout failed";
    var requiredModes = new[] { "false", "true", "recursive" };
    var workflowNames = new[] { "wf-dotnet-format.yml", "wf-dotnet-test.yml" };

    foreach (var workflowName in workflowNames)
    {
        var workflowPath = Path.Combine(repoRoot, ".github", "workflows", workflowName);
        var schemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", Path.ChangeExtension(workflowName, ".schema.json"));
        if (!File.Exists(workflowPath))
        {
            AddFailure($"{workflowPath}: .NET workflow is required for private submodule checkout validation.");
            continue;
        }

        var workflowInputs = ReadWorkflowInputs(workflowPath);
        var checkoutSubmodules = workflowInputs.GetValueOrDefault(checkoutSubmodulesInput);
        if (checkoutSubmodules is null
            || !string.Equals(NormalizeWorkflowInputType(checkoutSubmodules.Type), "string", StringComparison.Ordinal)
            || checkoutSubmodules.Required
            || !checkoutSubmodules.HasDefault
            || !string.Equals(NormalizeWorkflowDefault(checkoutSubmodules), "string:false", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: checkout-submodules must be an optional string input defaulting to false.");
        }

        RequireWorkflowSecret(workflowPath, "SUBMODULES_TOKEN");

        var workflowText = File.ReadAllText(workflowPath);
        foreach (var requiredToken in new[]
                 {
                     checkoutTokenExpression,
                     checkoutSubmodulesExpression,
                     "persist-credentials: false",
                     invalidModeMessage,
                     checkoutFailureMessage,
                     "github.event.pull_request.head.repo.fork",
                 })
        {
            if (!workflowText.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{workflowPath}: private submodule checkout must contain '{requiredToken}'.");
            }
        }

        if (workflowText.Contains("secrets: inherit", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: private submodule checkout must not inherit caller secrets.");
        }

        if (!File.Exists(schemaPath))
        {
            AddFailure($"{schemaPath}: checkout-submodules schema is required.");
            continue;
        }

        using var schema = JsonDocument.Parse(File.ReadAllText(schemaPath));
        if (!schema.RootElement.TryGetProperty("properties", out var properties)
            || !properties.TryGetProperty(checkoutSubmodulesInput, out var inputDefinition)
            || !inputDefinition.TryGetProperty("enum", out var enumDefinition)
            || enumDefinition.ValueKind != JsonValueKind.Array
            || !enumDefinition.EnumerateArray()
                .Where(value => value.ValueKind == JsonValueKind.String)
                .Select(value => value.GetString())
                .SequenceEqual(requiredModes, StringComparer.Ordinal))
        {
            AddFailure($"{schemaPath}: checkout-submodules must enumerate false, true, and recursive in that order.");
        }
    }
}

void ValidateNuGetPackSymbolContract()
{
    foreach (var relativePath in new[]
             {
                 Path.Combine(".github", "actions", "dotnet-pack-nuget", "action.yml"),
                 Path.Combine(".github", "workflows", "wf-verify-publish-nuget.yml"),
                 Path.Combine(".github", "workflows", "wf-publish-nuget.yml")
             })
    {
        var contractPath = Path.Combine(repoRoot, relativePath);
        if (!File.Exists(contractPath))
        {
            continue;
        }

        var contractText = File.ReadAllText(contractPath);
        if (contractText.Contains("--symbol-package-format", StringComparison.Ordinal))
        {
            AddFailure($"{contractPath}: dotnet pack must set SymbolPackageFormat with -p:SymbolPackageFormat=snupkg, not unsupported CLI switch --symbol-package-format.");
        }

        if (relativePath.Contains($"dotnet-pack-nuget{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            && !contractText.Contains("-p:SymbolPackageFormat=snupkg", StringComparison.Ordinal))
        {
            AddFailure($"{contractPath}: NuGet symbol packages must pass -p:SymbolPackageFormat=snupkg to dotnet pack.");
        }
    }
}

void ValidateSplitVerificationWorkflowsContract()
{
    var expectedVerifyWorkflows = new[]
    {
        "wf-verify-release-semantic.yml",
        "wf-verify-publish-nuget.yml",
        "wf-verify-publish-container-dotnet.yml",
        "wf-verify-publish-container-generic.yml",
        "wf-verify-deploy-k8s-aspire.yml",
    };

    foreach (var workflowName in expectedVerifyWorkflows)
    {
        var workflowPath = Path.Combine(repoRoot, ".github", "workflows", workflowName);
        var schemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", Path.ChangeExtension(workflowName, ".schema.json"));
        if (!File.Exists(workflowPath))
        {
            AddFailure($"{workflowPath}: verification workflow is required for dry-run/no-environment validation.");
            continue;
        }

        if (!File.Exists(schemaPath))
        {
            AddFailure($"{schemaPath}: verification workflow schema is required.");
        }

        var workflowText = File.ReadAllText(workflowPath);
        var normalizedWorkflowText = NormalizeLineEndings(workflowText);
        if (Regex.IsMatch(workflowText, @"(?m)^\s*environment:\s*"))
        {
            AddFailure($"{workflowPath}: verification workflows must not bind GitHub environments.");
        }

        if (workflowName == "wf-verify-release-semantic.yml"
            && !normalizedWorkflowText.Contains("permissions:\n      contents: write", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: semantic-release dry-run verification must request contents: write because semantic-release verifies tag push access.");
        }

        if (Regex.IsMatch(workflowText, @"(?m)^\s*dry-run:\s*$"))
        {
            AddFailure($"{workflowPath}: verification workflows must not expose dry-run; verification is the only mode.");
        }
    }

    var noDryRunWorkflows = new[]
    {
        "wf-release-semantic.yml",
        "wf-publish-nuget.yml",
        "wf-deploy-k8s-aspire.yml",
    };

    foreach (var workflowName in noDryRunWorkflows)
    {
        var workflowPath = Path.Combine(repoRoot, ".github", "workflows", workflowName);
        if (!File.Exists(workflowPath))
        {
            continue;
        }

        if (WorkflowDefinesInput(workflowPath, "dry-run"))
        {
            AddFailure($"{workflowPath}: production workflow must not expose dry-run; use the matching wf-verify-* workflow.");
        }
    }
}

void ValidateCoverageReportContract()
{
    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-dotnet-test.yml");
    var schemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", "wf-dotnet-test.schema.json");
    var actionPath = Path.Combine(repoRoot, ".github", "actions", "dotnet-coverage-report", "action.yml");
    var scriptPath = Path.Combine(repoRoot, ".github", "actions", "dotnet-coverage-report", "run-coverage-report.cs");

    if (File.Exists(workflowPath))
    {
        var workflowText = File.ReadAllText(workflowPath);
        if (!workflowText.Contains("uses: ./.ci/arkanis-ci/.github/actions/dotnet-coverage-report", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: .NET test workflow must use dotnet-coverage-report action when enabled.");
        }
    }

    if (!File.Exists(schemaPath))
    {
        AddFailure($"{schemaPath}: .NET test workflow schema is required.");
    }

    if (!File.Exists(actionPath))
    {
        AddFailure($"{actionPath}: dotnet-coverage-report composite action is required.");
    }
    else
    {
        var actionText = File.ReadAllText(actionPath);
        if (!actionText.Contains("dotnet run --file", StringComparison.Ordinal))
        {
            AddFailure($"{actionPath}: dotnet-coverage-report action must delegate command logic to a .NET file script.");
        }
    }

    if (!File.Exists(scriptPath))
    {
        AddFailure($"{scriptPath}: dotnet-coverage-report .NET file script is required.");
    }
    else
    {
        var scriptText = File.ReadAllText(scriptPath);
        foreach (var requiredToken in new[] { "#:package CliWrap@", "reportgenerator", "gh", "pr", "comment" })
        {
            if (!scriptText.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{scriptPath}: dotnet-coverage-report script must contain {requiredToken}.");
            }
        }
    }
}

async Task ValidateDotNetTestPlatformInvocationContractAsync()
{
    if (OperatingSystem.IsWindows())
    {
        // The workflow explicitly executes this step in Bash.
        // Run the behavioral contract in the Linux CI environment where the shell and glob semantics are authoritative.
        Console.WriteLine("Skipped .NET test-platform invocation contract on Windows.");
        return;
    }

    var bash = FindExecutableOnPath("bash");
    if (bash is null)
    {
        AddFailure("bash executable is required to validate the .NET test-platform invocation contract.");
        return;
    }

    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-dotnet-test.yml");
    if (!File.Exists(workflowPath))
    {
        AddFailure($"{workflowPath}: .NET test workflow is required for test-platform invocation validation.");
        return;
    }

    var testPlatformInput = ReadWorkflowInputs(workflowPath).GetValueOrDefault("test-platform");
    if (testPlatformInput is null
        || !string.Equals(NormalizeWorkflowInputType(testPlatformInput.Type), "string", StringComparison.Ordinal)
        || testPlatformInput.Required
        || !testPlatformInput.HasDefault
        || !string.Equals(NormalizeWorkflowDefault(testPlatformInput), "string:vstest", StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: test-platform must remain an optional string input defaulting to vstest.");
    }

    var workflowLines = File.ReadAllLines(workflowPath);
    if (!workflowLines.Contains("          VSTEST_ARTIFACTS_BASE_DIRECTORY: ${{ runner.temp }}", StringComparer.Ordinal)
        || workflowLines.Any(line => line.Contains("VSTEST_ARTIFACTS_DIRECTORY:", StringComparison.Ordinal)))
    {
        AddFailure($"{workflowPath}: the SDK must receive runner.temp as its artifacts base and own the private session-directory variable.");
    }

    var testStepStart = Array.FindIndex(workflowLines, line => line.StartsWith("      - name: Test ", StringComparison.Ordinal));
    var testStepEnd = testStepStart >= 0
        ? Array.FindIndex(workflowLines, testStepStart + 1, line => line.StartsWith("      - name: ", StringComparison.Ordinal))
        : -1;
    if (testStepStart < 0)
    {
        AddFailure($"{workflowPath}: could not extract the test-step Bash invocation for behavioral validation.");
        return;
    }

    if (testStepEnd < 0)
    {
        testStepEnd = workflowLines.Length;
    }

    var testStepRun = Array.FindIndex(
        workflowLines,
        testStepStart,
        testStepEnd - testStepStart,
        line => string.Equals(line, "        run: |", StringComparison.Ordinal));
    if (testStepRun < 0)
    {
        AddFailure($"{workflowPath}: test-step Bash invocation is required for behavioral validation.");
        return;
    }

    var testStepScript = string.Join(
        '\n',
        workflowLines
            .Skip(testStepRun + 1)
            .Take(testStepEnd - testStepRun - 1)
            .Select(line => line.Length == 0 ? string.Empty : line[10..]));
    var tempRoot = Path.Combine(Path.GetTempPath(), "arkanis-ci-dotnet-test-platform", Guid.NewGuid().ToString("N"));
    var fakeBin = Path.Combine(tempRoot, "fake-bin");
    var fakeDotnet = Path.Combine(fakeBin, "dotnet");
    var commandScript = Path.Combine(tempRoot, "test-step.sh");
    var commandArgumentsPath = Path.Combine(tempRoot, "dotnet-arguments.txt");
    var githubOutputPath = Path.Combine(tempRoot, "github-output.txt");
    var diagnosticsDirectory = Path.Combine(tempRoot, "artifacts", "test-diagnostics");
    var diagnosticsEnvironmentPath = Path.Combine(tempRoot, "diagnostics-directory.txt");

    try
    {
        Directory.CreateDirectory(fakeBin);
        File.WriteAllText(
            fakeDotnet,
            """
            #!/usr/bin/env bash
            printf '%s\n' "$@" > dotnet-arguments.txt
            printf '%s' "${TEST_DIAGNOSTICS_DIRECTORY:-}" > diagnostics-directory.txt

            if [[ "${TEST_PLATFORM}" == "mtp" && "${COVERAGE}" == "true" ]]; then
              mkdir -p artifacts/test-results/first artifacts/test-results/second
              touch artifacts/test-results/first/first.cobertura.xml artifacts/test-results/second/second.cobertura.xml
            fi

            if [[ "${TEST_DIAGNOSTICS}" == "true" ]]; then
              sleep "${FAKE_DOTNET_DELAY:-1}" &
              printf '%s' "$!" > controlled-child-pid.txt
              wait "$!"
            fi
            exit "${FAKE_DOTNET_EXIT_CODE}"
            """.ReplaceLineEndings("\n"));
        File.SetUnixFileMode(
            fakeDotnet,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        File.WriteAllText(commandScript, testStepScript);
        var samplerPath = Path.Combine(tempRoot, ".ci", "arkanis-ci", "scripts", "run-dotnet-test-diagnostics.sh");
        Directory.CreateDirectory(Path.GetDirectoryName(samplerPath)!);
        File.Copy(Path.Combine(repoRoot, "scripts", "run-dotnet-test-diagnostics.sh"), samplerPath);

        async Task<(int ExitCode, string Output, string[] Arguments, string GitHubOutput, string[] CoverageFiles)> ExecuteTestStepAsync(
            string platform,
            string filter,
            bool coverage,
            string settings = "",
            bool diagnostics = false,
            int commandExitCode = 0)
        {
            if (File.Exists(commandArgumentsPath))
            {
                File.Delete(commandArgumentsPath);
            }
            if (File.Exists(diagnosticsEnvironmentPath))
            {
                File.Delete(diagnosticsEnvironmentPath);
            }
            if (Directory.Exists(diagnosticsDirectory))
            {
                Directory.Delete(diagnosticsDirectory, recursive: true);
            }

            File.WriteAllText(githubOutputPath, string.Empty);
            var result = await Cli.Wrap(bash)
                .WithArguments([commandScript])
                .WithWorkingDirectory(tempRoot)
                .WithEnvironmentVariables(new Dictionary<string, string?>
                {
                    ["PATH"] = fakeBin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                    ["SOLUTION"] = "Example.slnx",
                    ["CONFIGURATION"] = "Release",
                    ["TEST_PLATFORM"] = platform,
                    ["TEST_FILTER"] = filter,
                    ["TEST_SETTINGS"] = settings,
                    ["TEST_DIAGNOSTICS"] = diagnostics ? "true" : "false",
                    ["FAKE_DOTNET_EXIT_CODE"] = commandExitCode.ToString(CultureInfo.InvariantCulture),
                    ["COVERAGE"] = coverage ? "true" : "false",
                    ["GITHUB_OUTPUT"] = githubOutputPath
                })
                .WithValidation(CommandResultValidation.None)
                .ExecuteBufferedAsync();

            var arguments = File.Exists(commandArgumentsPath)
                ? File.ReadAllLines(commandArgumentsPath)
                : [];
            var coverageFiles = Directory.Exists(Path.Combine(tempRoot, "artifacts", "test-results"))
                ? Directory.EnumerateFiles(Path.Combine(tempRoot, "artifacts", "test-results"), "*.cobertura.xml", SearchOption.AllDirectories)
                    .Select(path => Path.GetRelativePath(tempRoot, path).Replace('\\', '/'))
                    .Order(StringComparer.Ordinal)
                    .ToArray()
                : [];
            return (result.ExitCode, result.StandardOutput + result.StandardError, arguments, File.ReadAllText(githubOutputPath), coverageFiles);
        }

        var mtp = await ExecuteTestStepAsync("mtp", string.Empty, coverage: true);
        var expectedMtpArguments = new[]
        {
            "test",
            "--solution", "Example.slnx",
            "--configuration", "Release",
            "--no-build",
            "--verbosity", "normal",
            "--results-directory", "artifacts/test-results",
            "--coverage",
            "--coverage-output-format", "cobertura"
        };
        if (mtp.ExitCode != 0 || !mtp.Arguments.SequenceEqual(expectedMtpArguments, StringComparer.Ordinal))
        {
            AddFailure($"{workflowPath}: MTP must invoke dotnet test with --solution and MTP coverage options only. Arguments: {string.Join(" ", mtp.Arguments)}. {mtp.Output}");
        }

        if (mtp.Arguments.Any(argument => argument == "--logger" || argument.StartsWith("--collect:", StringComparison.Ordinal)))
        {
            AddFailure($"{workflowPath}: MTP invocation must not pass VSTest loggers or collectors.");
        }

        if (!mtp.GitHubOutput.Contains("coverage-reports=artifacts/test-results/**/*.cobertura.xml", StringComparison.Ordinal)
            || mtp.CoverageFiles.Length != 2)
        {
            AddFailure($"{workflowPath}: MTP coverage must publish a recursive glob that accepts every generated Cobertura file.");
        }

        var rejectedMtpFilter = await ExecuteTestStepAsync("mtp", "Category=Fast", coverage: true);
        if (rejectedMtpFilter.ExitCode == 0 || rejectedMtpFilter.Arguments.Length != 0)
        {
            AddFailure($"{workflowPath}: MTP must reject VSTest test-filter before invoking dotnet test.");
        }

        var vstest = await ExecuteTestStepAsync("vstest", "Category=Fast", coverage: true);
        var expectedVstestArguments = new[]
        {
            "test", "Example.slnx",
            "--configuration", "Release",
            "--no-build",
            "--verbosity", "normal",
            "--logger", "trx;LogFilePrefix=test-results",
            "--results-directory", "artifacts/test-results",
            "--filter", "Category=Fast",
            "--collect:XPlat Code Coverage"
        };
        if (vstest.ExitCode != 0 || !vstest.Arguments.SequenceEqual(expectedVstestArguments, StringComparer.Ordinal)
            || !vstest.GitHubOutput.Contains("coverage-reports=artifacts/test-results/**/coverage.cobertura.xml", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: VSTest must preserve its logger, filter, collector, and coverage-report contract. Arguments: {string.Join(" ", vstest.Arguments)}. {vstest.Output}");
        }

        if (Directory.Exists(diagnosticsDirectory) || !File.Exists(diagnosticsEnvironmentPath)
            || File.ReadAllText(diagnosticsEnvironmentPath).Length != 0)
        {
            AddFailure($"{workflowPath}: diagnostics must create no directory or consumer environment when disabled.");
        }

        var settingsPath = Path.Combine(tempRoot, "settings with spaces", "coverage.runsettings");
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, "<RunSettings/>");
        var relativeSettings = Path.GetRelativePath(tempRoot, settingsPath);
        var withSettings = await ExecuteTestStepAsync("vstest", "Category=Fast", coverage: true, settings: relativeSettings);
        string[] expectedSettingsArguments = [.. expectedVstestArguments[..^1], "--settings", settingsPath, expectedVstestArguments[^1]];
        if (withSettings.ExitCode != 0 || !withSettings.Arguments.SequenceEqual(expectedSettingsArguments, StringComparer.Ordinal))
        {
            AddFailure($"{workflowPath}: VSTest settings paths must be absolute, quoted as one argument, and preserve the existing invocation. {withSettings.Output}");
        }

        var missingSettings = await ExecuteTestStepAsync("vstest", string.Empty, coverage: true, settings: "missing.runsettings");
        if (missingSettings.ExitCode == 0 || missingSettings.Arguments.Length != 0)
        {
            AddFailure($"{workflowPath}: missing VSTest settings must fail before tests execute.");
        }
        var mtpSettings = await ExecuteTestStepAsync("mtp", string.Empty, coverage: true, settings: settingsPath);
        if (mtpSettings.ExitCode == 0 || mtpSettings.Arguments.Length != 0)
        {
            AddFailure($"{workflowPath}: MTP must reject VSTest settings before tests execute.");
        }

        var diagnosticRun = await ExecuteTestStepAsync("vstest", "Category=Fast", coverage: true, diagnostics: true, commandExitCode: 37);
        var statusPath = Path.Combine(diagnosticsDirectory, "process-status.log");
        var processPath = Path.Combine(diagnosticsDirectory, "process-memory.tsv");
        var cgroupPath = Path.Combine(diagnosticsDirectory, "cgroup-memory.log");
        if (diagnosticRun.ExitCode != 37 || !diagnosticRun.Arguments.SequenceEqual(expectedVstestArguments, StringComparer.Ordinal)
            || !File.Exists(diagnosticsEnvironmentPath)
            || !string.Equals(File.ReadAllText(diagnosticsEnvironmentPath), diagnosticsDirectory, StringComparison.Ordinal)
            || !File.Exists(statusPath) || !File.Exists(processPath) || !File.Exists(cgroupPath))
        {
            AddFailure($"{workflowPath}: opted-in diagnostics must expose one absolute directory, preserve test arguments, write observations, and preserve the failing command status. {diagnosticRun.Output}");
        }
        else
        {
            var status = File.ReadAllText(statusPath);
            var processRows = File.ReadAllLines(processPath).Skip(1).Select(line => line.Split('\t')).ToArray();
            if (!status.Contains("Test command exit status: 37", StringComparison.Ordinal)
                || processRows.Length == 0
                || processRows.Any(row => row.Length != 7 || row[2] == Environment.ProcessId.ToString(CultureInfo.InvariantCulture)))
            {
                AddFailure($"{workflowPath}: resource samples must observe the test subtree, exclude the validator ancestor, and retain the command result. {diagnosticRun.Output}");
            }
        }

        var mtpDiagnostics = await ExecuteTestStepAsync("mtp", string.Empty, coverage: true, diagnostics: true);
        if (mtpDiagnostics.ExitCode != 0 || !mtpDiagnostics.Arguments.SequenceEqual(expectedMtpArguments, StringComparer.Ordinal))
        {
            AddFailure($"{workflowPath}: MTP diagnostics must preserve MTP arguments and must not add VSTest trace options. {mtpDiagnostics.Output}");
        }

        foreach (var (signal, expectedStatus) in new[] { ("TERM", 143), ("INT", 130) })
        {
            var childPidPath = Path.Combine(tempRoot, "controlled-child-pid.txt");
            File.Delete(childPidPath);
            var cancellationDirectory = Path.Combine(tempRoot, "artifacts", "cancel-" + signal);
            var startInfo = new System.Diagnostics.ProcessStartInfo(bash)
            {
                WorkingDirectory = tempRoot,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var argument in new[] { samplerPath, fakeDotnet, "test", "Example.slnx" })
            {
                startInfo.ArgumentList.Add(argument);
            }
            startInfo.Environment["TEST_DIAGNOSTICS_DIRECTORY"] = cancellationDirectory;
            startInfo.Environment["TEST_DIAGNOSTICS"] = "true";
            startInfo.Environment["TEST_PLATFORM"] = "vstest";
            startInfo.Environment["COVERAGE"] = "false";
            startInfo.Environment["FAKE_DOTNET_EXIT_CODE"] = "0";
            startInfo.Environment["FAKE_DOTNET_DELAY"] = "60";
            using var process = System.Diagnostics.Process.Start(startInfo)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            try
            {
                while (!File.Exists(childPidPath) || new FileInfo(childPidPath).Length == 0)
                {
                    await Task.Delay(50, deadline.Token);
                }
                var childPid = File.ReadAllText(childPidPath);
                var signalResult = await Cli.Wrap(bash)
                    .WithArguments(["-c", "kill -\"$1\" \"$2\"", "signal-owned-wrapper", signal, process.Id.ToString(CultureInfo.InvariantCulture)])
                    .WithValidation(CommandResultValidation.None)
                    .ExecuteBufferedAsync(deadline.Token);
                await process.WaitForExitAsync(deadline.Token);
                var samplerLine = File.ReadAllLines(Path.Combine(cancellationDirectory, "process-status.log"))
                    .FirstOrDefault(line => line.StartsWith("Sampler PID: ", StringComparison.Ordinal));
                IEnumerable<string> descendants = File.Exists(Path.Combine(cancellationDirectory, "process-memory.tsv"))
                    ? File.ReadAllLines(Path.Combine(cancellationDirectory, "process-memory.tsv")).Skip(1)
                        .Select(line => line.Split('\t')[2]).Append(childPid).Distinct(StringComparer.Ordinal)
                    : [childPid];
                var liveDescendants = descendants.Append(samplerLine?["Sampler PID: ".Length..] ?? string.Empty)
                    .Where(pid => pid.Length > 0 && IsLiveLinuxProcess(pid)).ToArray();
                if (signalResult.ExitCode != 0 || process.ExitCode != expectedStatus || liveDescendants.Length != 0)
                {
                    AddFailure($"{workflowPath}: {signal} cancellation must return {expectedStatus} and leave no live owned test descendants or sampler. Live PIDs: {string.Join(", ", liveDescendants)}. {(output.IsCompleted ? await output : "Output still open.")} {(error.IsCompleted ? await error : "Error output still open.")}");
                }
            }
            catch (OperationCanceledException)
            {
                AddFailure($"{workflowPath}: {signal} cancellation did not finish within the bounded cleanup deadline.");
            }
            finally
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync();
                }
            }
        }

        static bool IsLiveLinuxProcess(string pid)
        {
            var statPath = Path.Combine("/proc", pid, "stat");
            if (!File.Exists(statPath))
            {
                return false;
            }
            try
            {
                var stat = File.ReadAllText(statPath);
                var stateStart = stat.LastIndexOf(')') + 2;
                return stateStart < stat.Length && stat[stateStart] is not ('Z' or 'X');
            }
            catch (IOException)
            {
                return false;
            }
        }
    }
    finally
    {
        if (Directory.Exists(tempRoot))
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }
}

void ValidateGeneratedCodeContract()
{
    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-setup-dotnet-generated-code.yml");
    var schemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", "wf-setup-dotnet-generated-code.schema.json");
    var actionPath = Path.Combine(repoRoot, ".github", "actions", "dotnet-generated-code-diff", "action.yml");
    var scriptBuildPropsPath = Path.Combine(repoRoot, ".github", "actions", "dotnet-generated-code-diff", "Directory.Build.props");
    var scriptPath = Path.Combine(repoRoot, ".github", "actions", "dotnet-generated-code-diff", "run-generated-code-diff.cs");

    if (!File.Exists(workflowPath))
    {
        AddFailure($"{workflowPath}: .NET generated code workflow is required.");
    }
    else
    {
        var workflowText = File.ReadAllText(workflowPath);
        if (!workflowText.Contains("uses: ./.ci/arkanis-ci/.github/actions/dotnet-generated-code-diff", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: .NET generated code workflow must use dotnet-generated-code-diff action.");
        }
    }

    if (!File.Exists(schemaPath))
    {
        AddFailure($"{schemaPath}: .NET generated code workflow schema is required.");
    }

    if (!File.Exists(actionPath))
    {
        AddFailure($"{actionPath}: dotnet-generated-code-diff composite action is required.");
    }
    else
    {
        var actionText = File.ReadAllText(actionPath);
        if (!actionText.Contains("dotnet run --file", StringComparison.Ordinal))
        {
            AddFailure($"{actionPath}: dotnet-generated-code-diff action must delegate command logic to a .NET file script.");
        }

        if (!actionText.Contains("ACTION_RUNNER_DEBUG: ${{ runner.debug || '0' }}", StringComparison.Ordinal))
        {
            AddFailure($"{actionPath}: dotnet-generated-code-diff action must pass runner.debug to its file script.");
        }
    }

    if (!File.Exists(scriptPath))
    {
        AddFailure($"{scriptPath}: dotnet-generated-code-diff .NET file script is required.");
    }
    else
    {
        var scriptText = File.ReadAllText(scriptPath);
        foreach (var requiredToken in new[] { "#:package CliWrap@", "git", "diff", "ls-files", ":(exclude)**/bin/**", ":(exclude)**/obj/**" })
        {
            if (!scriptText.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{scriptPath}: dotnet-generated-code-diff script must contain {requiredToken}.");
            }
        }
    }

    if (!File.Exists(scriptBuildPropsPath))
    {
        AddFailure($"{scriptBuildPropsPath}: dotnet-generated-code-diff must isolate its .NET file script from caller Directory.Build.props.");
    }
    else
    {
        var scriptBuildPropsText = File.ReadAllText(scriptBuildPropsPath);
        if (!scriptBuildPropsText.Contains("<ImportDirectoryBuildTargets>false</ImportDirectoryBuildTargets>", StringComparison.Ordinal))
        {
            AddFailure($"{scriptBuildPropsPath}: dotnet-generated-code-diff must disable caller Directory.Build.targets import.");
        }
    }
}

/*
 * Summary:
 *   Pins wf-publish-docs-openviking.yml's cross-repository and credential contract.
 *
 * Remarks:
 *   The default include-paths must equal ArkanisCorporation/repo-standards OPENVIKING_DOC_GLOBS
 *   and the paths filter of its caller template, or adopted repos publish a different doc set
 *   than the one that triggers them. The key is plain runner env, so the workflow must mask it
 *   itself and keep it off curl's command line; the default-branch gate keeps PR content out of
 *   the mirror.
 */
void ValidateOpenVikingDocsContract()
{
    string[] expectedDocGlobs =
    [
        "README.md",
        "AGENTS.md",
        "CLAUDE.md",
        "docs/**/*.md",
        ".claude/rules/**/*.md",
        ".claude/context/**/*.md",
        "openspec/specs/**/*.md",
    ];
    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-publish-docs-openviking.yml");
    if (!File.Exists(workflowPath))
    {
        AddFailure($"{workflowPath}: OpenViking docs workflow is required.");
        return;
    }

    var includePaths = ReadWorkflowInputs(workflowPath).GetValueOrDefault("include-paths")?.Default as string ?? "";
    var actualDocGlobs = includePaths.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    if (!actualDocGlobs.SequenceEqual(expectedDocGlobs, StringComparer.Ordinal))
    {
        AddFailure($"{workflowPath}: include-paths default must be exactly [{string.Join(", ", expectedDocGlobs)}] to match repo-standards OPENVIKING_DOC_GLOBS; found [{string.Join(", ", actualDocGlobs)}].");
    }

    var workflowText = NormalizeLineEndings(File.ReadAllText(workflowPath));
    foreach (var requiredToken in new[]
             {
                 "echo \"::add-mask::${OPENVIKING_API_KEY}\"",
                 "curl -K -",
                 "DEFAULT_REF: refs/heads/${{ github.event.repository.default_branch }}",
                 "pull_request | pull_request_target)",
                 "REPOSITORY_NAME: ${{ github.event.repository.name }}",
             })
    {
        if (!workflowText.Contains(requiredToken, StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: OpenViking docs workflow must contain {requiredToken}.");
        }
    }

    if (Regex.IsMatch(workflowText, @"X-API-Key:\s*\$\{?OPENVIKING_API_KEY") || workflowText.Contains("secrets.", StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: the OpenViking key must come only from runner env and never be passed as a curl argument.");
    }
}

void ValidateWorkflowLintContract()
{
    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-lint-github-actions.yml");
    var schemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", "wf-lint-github-actions.schema.json");

    if (!File.Exists(workflowPath))
    {
        AddFailure($"{workflowPath}: GitHub Actions lint workflow is required.");
    }
    else
    {
        var workflowText = File.ReadAllText(workflowPath);
        // setup-node and raven-actions/actionlint presence are enforced major-agnostically
        // by the ordering check below (both indices must be >= 0). ActionlintVersion stays a
        // literal on purpose -- it pins the actionlint binary, not the wrapper action major.
        // Python/Node versions are checked by ValidateLintToolchainVersionContract.
        foreach (var requiredToken in new[] { "package-manager-cache: false", $"version: {ActionlintVersion}", "cache: ${{ inputs.enable-cache }}", "runs-on-self-hosted", "enable-cache" })
        {
            if (!workflowText.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{workflowPath}: GitHub Actions lint workflow must contain {requiredToken}.");
            }
        }

        var setupNodeIndex = UsesActionRefIndex(workflowText, "actions/setup-node");
        var actionlintIndex = UsesActionRefIndex(workflowText, "raven-actions/actionlint");
        if (setupNodeIndex < 0 || actionlintIndex < 0 || setupNodeIndex > actionlintIndex)
        {
            AddFailure($"{workflowPath}: GitHub Actions lint workflow must set up Node.js before raven-actions/actionlint.");
        }

        foreach (var requiredReportingToken in new[] { "Set up Python", "Set up Node.js + npm", "python --version", "pyflakes --version", "node --version", "npm --version", "| Python |", "| pyflakes |", "| Node |", "| npm |" })
        {
            if (!workflowText.Contains(requiredReportingToken, StringComparison.Ordinal))
            {
                AddFailure($"{workflowPath}: GitHub Actions lint workflow must report {requiredReportingToken} after setting up Python, pyflakes, Node.js, and npm.");
            }
        }
    }

    if (!File.Exists(schemaPath))
    {
        AddFailure($"{schemaPath}: GitHub Actions lint workflow schema is required.");
    }
}

void ValidatePlatformSelftestContract()
{
    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-platform-selftest.yml");
    if (!File.Exists(workflowPath))
    {
        AddFailure($"{workflowPath}: platform selftest workflow is required.");
        return;
    }

    var workflowText = File.ReadAllText(workflowPath);
    var setupPythonIndex = UsesActionRefIndex(workflowText, "actions/setup-python");
    var setupNodeIndex = UsesActionRefIndex(workflowText, "actions/setup-node");
    var actionlintIndex = UsesActionRefIndex(workflowText, "raven-actions/actionlint");
    var validatorIndex = workflowText.IndexOf("dotnet run --file scripts/validate-workflows.cs", StringComparison.Ordinal);

    // setup-python and setup-node presence is enforced major-agnostically by the ordering
    // checks below (setupPythonIndex / setupNodeIndex must be >= 0), so their `uses:` refs
    // are intentionally absent from this literal token list. Python/Node versions are checked
    // by ValidateLintToolchainVersionContract.
    foreach (var requiredToken in new[] { "pyflakes==3.4.0", "package-manager-cache: false", "dotnet run --file tests/nuget-auth-source-names.cs --no-launch-profile", "dotnet run --file tests/helm-release-guard.cs --no-launch-profile", "dotnet run --file tests/release-backpropagation.cs --no-launch-profile", "python --version", "pyflakes --version", "node --version", "npm --version", "- Python: \\`", "- pyflakes: \\`", "- Node: \\`", "- npm: \\`" })
    {
        if (!workflowText.Contains(requiredToken, StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: platform selftest workflow must contain {requiredToken}.");
        }
    }

    if (actionlintIndex < 0)
    {
        AddFailure($"{workflowPath}: platform selftest must run raven-actions/actionlint@v2 before the contract validator.");
    }
    else if (setupPythonIndex < 0 || setupPythonIndex > actionlintIndex)
    {
        AddFailure($"{workflowPath}: platform selftest must set up Python and pyflakes before raven-actions/actionlint.");
    }
    else if (setupNodeIndex < 0 || setupNodeIndex > actionlintIndex)
    {
        AddFailure($"{workflowPath}: platform selftest must set up Node.js before raven-actions/actionlint.");
    }
    else if (validatorIndex >= 0 && actionlintIndex > validatorIndex)
    {
        AddFailure($"{workflowPath}: platform selftest actionlint step must run before scripts/validate-workflows.cs.");
    }

    if (!Regex.IsMatch(workflowText, $@"(?m)^\s*version:\s*{Regex.Escape(ActionlintVersion)}\s*$"))
    {
        AddFailure($"{workflowPath}: platform selftest actionlint version must be pinned to {ActionlintVersion}.");
    }

    if (!Regex.IsMatch(workflowText, @"(?m)^\s*flags:\s*-color\s*$"))
    {
        AddFailure($"{workflowPath}: platform selftest actionlint step must pass '-color' for consistent diagnostics.");
    }
}

/*
 * Summary:
 *   Checks the Python and Node.js versions pinned by the two actionlint workflows without
 *   hardcoding which versions they are.
 *
 * Remarks:
 *   Renovate bumps `python-version` / `node-version` on actions/setup-python and
 *   actions/setup-node in place (ci#28 moved 3.14 -> 3.15 and turned this validator red
 *   because it required the old literal). The versions are read from the workflows, so a
 *   Renovate bump passes untouched. What stays enforced: each version is an explicit literal
 *   of the expected shape, both workflows agree, and the setup step names carry no version,
 *   since Renovate never rewrites step names and a versioned name silently goes stale.
 *   The installed versions are still reported at runtime via `python --version` / `node --version`.
 */
void ValidateLintToolchainVersionContract()
{
    var pins = new (string Action, string Input, string Pattern, string Example, string StepName)[]
    {
        ("actions/setup-python", "python-version", @"^\d+\.\d+$", "3.15", "Set up Python"),
        ("actions/setup-node", "node-version", @"^\d+\.x$", "24.x", "Set up Node.js + npm"),
    };

    var workflowVersions = new List<(string Path, string Input, string Version)>();
    foreach (var fileName in new[] { "wf-lint-github-actions.yml", "wf-platform-selftest.yml" })
    {
        var workflowPath = Path.Combine(repoRoot, ".github", "workflows", fileName);
        if (!File.Exists(workflowPath))
        {
            // Absence is already reported by the lint / selftest contracts.
            continue;
        }

        var workflowText = NormalizeLineEndings(File.ReadAllText(workflowPath));
        foreach (var (action, input, pattern, example, stepName) in pins)
        {
            var version = ActionWithInput(workflowText, action, input);
            if (version is null)
            {
                AddFailure($"{workflowPath}: {action} step must pass a quoted literal {input} (e.g. {input}: \"{example}\").");
                continue;
            }

            if (!Regex.IsMatch(version, pattern))
            {
                AddFailure($"{workflowPath}: {action} {input} must match {pattern} (e.g. \"{example}\"), found \"{version}\".");
            }

            if (!Regex.IsMatch(workflowText, $@"(?m)^\s*- name: {Regex.Escape(stepName)}\s*$"))
            {
                AddFailure($"{workflowPath}: {action} step must be named exactly '{stepName}' (no version; Renovate does not update step names).");
            }

            workflowVersions.Add((workflowPath, input, version));
        }
    }

    foreach (var group in workflowVersions.GroupBy(entry => entry.Input))
    {
        if (group.Select(entry => entry.Version).Distinct(StringComparer.Ordinal).Count() > 1)
        {
            var found = string.Join(", ", group.Select(entry => $"{Path.GetFileName(entry.Path)}=\"{entry.Version}\""));
            AddFailure($"Actionlint workflows must pin the same {group.Key}; found {found}.");
        }
    }
}

void ValidateJobDisplayNameContract()
{
    var expectedWorkflowJobNames = new[]
    {
        ("wf-release-semantic.yml", "    name: ${{ github.head_ref || github.ref_name }} @ ${{ inputs.environment-name }}"),
        ("wf-release-backpropagation.yml", "    name: ${{ inputs.new-version }} @ ${{ inputs.default-branch }}"),
        ("wf-publish-nuget.yml", "    name: ${{ inputs.version }} @ ${{ inputs.environment-name }}"),
        ("wf-publish-container-dotnet.yml", "    name: ${{ inputs.version || inputs.version-tag }} @ ${{ inputs.environment-name }}"),
        ("wf-deploy-k8s-aspire.yml", "    name: ${{ inputs.image-tag || inputs.kubernetes-namespace }} @ ${{ inputs.environment-name }}"),
        ("wf-verify-release-semantic.yml", "    name: ${{ github.head_ref || github.ref_name }}"),
        ("wf-verify-publish-nuget.yml", "    name: ${{ inputs.version }}"),
        ("wf-verify-publish-container-dotnet.yml", "    name: ${{ inputs.version || inputs.version-tag }}"),
        ("wf-publish-container-generic.yml", "    name: ${{ inputs.version || inputs.version-tag }} @ ${{ inputs.environment-name }}"),
        ("wf-verify-publish-container-generic.yml", "    name: ${{ inputs.version || inputs.version-tag }}"),
        ("wf-rust-check.yml", "    name: ${{ inputs.working-directory }} @ ${{ github.head_ref || github.ref_name }}"),
        ("wf-rust-check.yml", "    name: sqlx prepare ${{ inputs.working-directory }} @ ${{ github.head_ref || github.ref_name }}"),
        ("wf-rust-test.yml", "    name: ${{ inputs.working-directory }} @ ${{ github.head_ref || github.ref_name }}"),
        ("wf-verify-deploy-k8s-aspire.yml", "    name: ${{ inputs.image-tag || inputs.kubernetes-namespace }}"),
        ("wf-node-lint.yml", "    name: ${{ inputs.working-directory }} @ ${{ github.head_ref || github.ref_name }}"),
        ("wf-node-test.yml", "    name: ${{ inputs.working-directory }} @ ${{ github.head_ref || github.ref_name }}"),
        ("wf-node-build.yml", "    name: ${{ inputs.working-directory }} @ ${{ github.head_ref || github.ref_name }}"),
        ("wf-dotnet-format.yml", "    name: ${{ inputs.solution }} @ ${{ github.head_ref || github.ref_name }}"),
        ("wf-dotnet-test.yml", "    name: ${{ inputs.solution }} @ ${{ github.head_ref || github.ref_name }}"),
        ("wf-setup-dotnet-generated-code.yml", "    name: ${{ inputs.solution }} @ ${{ github.head_ref || github.ref_name }}"),
        ("wf-lint-github-actions.yml", "    name: workflows @ ${{ github.head_ref || github.ref_name }}"),
        ("wf-platform-selftest.yml", "    name: contracts @ ${{ github.head_ref || github.ref_name }}"),
        ("wf-publish-docs-openviking.yml", "    name: docs @ ${{ github.head_ref || github.ref_name }}"),
    };

    foreach (var (fileName, expectedNameLine) in expectedWorkflowJobNames)
    {
        var path = Path.Combine(repoRoot, ".github", "workflows", fileName);
        if (!File.Exists(path))
        {
            AddFailure($"{path}: workflow file is required for job display name contract.");
            continue;
        }

        if (!File.ReadAllText(path).Contains(expectedNameLine, StringComparison.Ordinal))
        {
            AddFailure($"{path}: job display name must be '{expectedNameLine.Trim()}'.");
        }
    }

    var releaseWorkflowPath = Path.Combine(repoRoot, ".github", "workflows", "release.yml");
    if (!File.Exists(releaseWorkflowPath))
    {
        AddFailure($"{releaseWorkflowPath}: release workflow is required for caller display name contract.");
    }
    else
    {
        var releaseText = File.ReadAllText(releaseWorkflowPath);
        foreach (var expectedNameLine in new[]
                 {
                     "    name: platform @ ${{ github.head_ref || github.ref_name }}",
                     "    name: typescript-pnpm lint @ ${{ github.head_ref || github.ref_name }}",
                     "    name: typescript-pnpm test @ ${{ github.head_ref || github.ref_name }}",
                     "    name: typescript-pnpm build @ ${{ github.head_ref || github.ref_name }}",
                     "    name: dotnet-nuget-library format @ ${{ github.head_ref || github.ref_name }}",
                     "    name: dotnet-nuget-library test @ ${{ github.head_ref || github.ref_name }}",
                     "    name: dotnet-nuget-verify @ ${{ github.head_ref || github.ref_name }}",
                     "    name: dotnet-container-verify @ ${{ github.head_ref || github.ref_name }}",
                     "    name: rust-workspace check @ ${{ github.head_ref || github.ref_name }}",
                     "    name: rust-workspace test @ ${{ github.head_ref || github.ref_name }}",
                     "    name: rust-workspace container-verify @ ${{ github.head_ref || github.ref_name }}",
                     "    name: docs-openviking dry-run @ ${{ github.head_ref || github.ref_name }}",
                     "    name: repo",
                     "    name: repo @ publish",
                 })
        {
            if (!releaseText.Contains(expectedNameLine, StringComparison.Ordinal))
            {
                AddFailure($"{releaseWorkflowPath}: caller display name must be '{expectedNameLine.Trim()}'.");
            }
        }
    }
}

void ValidateStepDisplayNameContract()
{
    var expectedWorkflowStepNames = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["wf-release-semantic.yml"] =
        [
            "      - name: Semantic Release @ ${{ inputs.semantic-release-version }} to ${{ inputs.environment-name }}",
            "      - name: Write release diagnostics @ ${{ steps.semantic-release.outputs.new_release_git_tag || github.ref_name }}",
        ],
        ["wf-verify-release-semantic.yml"] =
        [
            "      - name: Semantic Release (Dry Run) @ ${{ inputs.semantic-release-version }}",
            "      - name: Write release diagnostics @ ${{ steps.semantic-release.outputs.new_release_git_tag || github.ref_name }}",
        ],
        ["wf-publish-nuget.yml"] =
        [
            "      - name: Download package artifacts @ ${{ needs.pack.outputs.package-artifact-name }}",
            "      - name: Publish packages via Trusted Publishing @ ${{ inputs.source }}",
            "      - name: Publish packages via API key @ ${{ inputs.source }}",
        ],
        ["wf-publish-container-dotnet.yml"] =
        [
            "      - name: Publish image ${{ inputs.image }} @ ${{ inputs.platforms }}",
            "      - name: Write image metadata @ ${{ steps.build.outputs.digest || inputs.image }}",
        ],
        ["wf-verify-publish-container-dotnet.yml"] =
        [
            "      - name: Build image (Dry Run) @ ${{ inputs.image }}",
            "      - name: Write image metadata @ ${{ steps.build.outputs.digest || inputs.image }}",
        ],
        ["wf-publish-container-generic.yml"] =
        [
            "      - name: Publish image ${{ inputs.image }} @ ${{ inputs.platforms }}",
            "      - name: Write image metadata @ ${{ steps.build.outputs.digest || inputs.image }}",
        ],
        ["wf-verify-publish-container-generic.yml"] =
        [
            "      - name: Build image (Dry Run) @ ${{ inputs.image }}",
            "      - name: Write image metadata @ ${{ steps.build.outputs.digest || inputs.image }}",
        ],
        ["wf-rust-check.yml"] =
        [
            "      - name: Setup Rust toolchain @ ${{ inputs.working-directory }}/rust-toolchain.toml",
            "      - name: Verify formatting @ ${{ inputs.working-directory }}",
            "      - name: Clippy ${{ inputs.working-directory }} @ -D warnings",
            "      - name: cargo-deny ${{ inputs.working-directory }} @ ${{ inputs.cargo-deny-checks || 'all' }}",
            "      - name: Verify sqlx offline metadata @ ${{ inputs.working-directory }}",
        ],
        ["wf-rust-test.yml"] =
        [
            "      - name: Setup Rust toolchain @ ${{ inputs.working-directory }}/rust-toolchain.toml",
            "      - name: Test ${{ inputs.working-directory }} @ nextest profile ${{ inputs.nextest-profile }}",
        ],
        ["wf-publish-docs-openviking.yml"] =
        [
            "      - name: Collect docs @ ${{ github.sha }}",
            "      - name: Import docs into OpenViking @ ${{ steps.collect.outputs.target-uri }}",
            "      - name: Upload diagnostics @ ${{ github.event.repository.name }}-docs-openviking-${{ github.run_id }}-${{ github.run_attempt }}",
        ],
        ["wf-deploy-k8s-aspire.yml"] =
        [
            "      - name: Record release state @ ${{ inputs.helm-release-name || inputs.aspire-environment }}",
            "      - name: Aspire deploy ${{ inputs.apphost-project }} @ ${{ inputs.aspire-environment }}",
            "      - name: Verify or roll back release @ ${{ steps.release-state.outputs.helm-release || inputs.kubernetes-namespace }}",
            "      - name: Upload deployment artifacts @ ${{ github.event.repository.name }}-k8s-${{ inputs.environment-name }}-${{ github.run_id }}-${{ github.run_attempt }}",
        ],
        ["wf-verify-deploy-k8s-aspire.yml"] =
        [
            "      - name: Validate deployment inputs (Dry Run) @ ${{ inputs.kubernetes-namespace }}",
            "      - name: Upload deployment artifacts (Dry Run) @ ${{ github.event.repository.name }}-k8s-verify-${{ github.run_id }}-${{ github.run_attempt }}",
        ],
        ["wf-node-lint.yml"] =
        [
            "      - name: Setup Node.js @ ${{ inputs.node-version }} ${{ inputs.package-manager }}",
            "      - name: Lint ${{ inputs.working-directory }} @ ${{ inputs.lint-script }}",
        ],
        ["wf-node-test.yml"] =
        [
            "      - name: Setup Node.js @ ${{ inputs.node-version }} ${{ inputs.package-manager }}",
            "      - name: Test ${{ inputs.working-directory }} @ ${{ inputs.test-script }}",
        ],
        ["wf-node-build.yml"] =
        [
            "      - name: Setup Node.js @ ${{ inputs.node-version }} ${{ inputs.package-manager }}",
            "      - name: Build ${{ inputs.working-directory }} @ ${{ inputs.build-script }}",
        ],
        ["wf-dotnet-format.yml"] =
        [
            "      - name: Verify formatting @ ${{ inputs.solution }}",
            "      - name: Verify JetBrains CleanupCode @ ${{ inputs.profile }}",
        ],
        ["wf-dotnet-test.yml"] =
        [
            "      - name: Test ${{ inputs.solution }} @ ${{ inputs.configuration }} coverage=${{ inputs.coverage }}",
            "      - name: Generate coverage report @ ${{ inputs.coverage-reporttypes }}",
        ],
        ["wf-release-backpropagation.yml"] =
        [
            "      - name: Backpropagate ${{ inputs.release-ref-name }} -> ${{ inputs.default-branch }} @ ${{ inputs.new-version }}",
            "      - name: Publish summary @ ${{ steps.backpropagation.outputs.pr-url || inputs.default-branch }}",
        ],
        ["wf-platform-selftest.yml"] =
        [
            "      - name: Actionlint @ 1.7.12",
            "      - name: Validate workflow contracts @ scripts/validate-workflows.cs",
        ],
        ["wf-lint-github-actions.yml"] =
        [
            "      - name: Set up Python",
            "      - name: Actionlint @ caller workflows",
        ],
    };

    foreach (var (fileName, expectedStepNames) in expectedWorkflowStepNames)
    {
        var path = Path.Combine(repoRoot, ".github", "workflows", fileName);
        if (!File.Exists(path))
        {
            AddFailure($"{path}: workflow file is required for step display name contract.");
            continue;
        }

        var text = File.ReadAllText(path);
        foreach (var expectedStepName in expectedStepNames)
        {
            if (!text.Contains(expectedStepName, StringComparison.Ordinal))
            {
                AddFailure($"{path}: step display name must be '{expectedStepName.Trim()}'.");
            }
        }
    }
}

void ValidateReleaseBackpropagationContract()
{
    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-release-backpropagation.yml");
    var schemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", "wf-release-backpropagation.schema.json");
    var actionPath = Path.Combine(repoRoot, ".github", "actions", "release-backpropagation", "action.yml");
    var scriptPath = Path.Combine(repoRoot, ".github", "actions", "release-backpropagation", "run-backpropagation.cs");

    if (!File.Exists(workflowPath))
    {
        AddFailure($"{workflowPath}: release backpropagation workflow is required.");
    }
    else
    {
        var workflowText = File.ReadAllText(workflowPath);
        if (!workflowText.Contains("uses: ./.ci/arkanis-ci/.github/actions/release-backpropagation", StringComparison.Ordinal)
            || !workflowText.Contains("PR_AUTOMATION_PAT", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: release backpropagation workflow must use release-backpropagation action and pass PR_AUTOMATION_PAT.");
        }

        if (!Regex.IsMatch(workflowText, @"(?m)^\s*environment:\s*\$\{\{\s*inputs\.environment-name\s*\}\}\s*$"))
        {
            AddFailure($"{workflowPath}: release backpropagation workflow must bind the backpropagation job to inputs.environment-name.");
        }
    }

    if (!File.Exists(schemaPath))
    {
        AddFailure($"{schemaPath}: release backpropagation workflow schema is required.");
    }

    if (!File.Exists(actionPath))
    {
        AddFailure($"{actionPath}: release-backpropagation composite action is required.");
    }
    else if (!File.ReadAllText(actionPath).Contains("dotnet run --file", StringComparison.Ordinal))
    {
        AddFailure($"{actionPath}: release-backpropagation action must delegate command logic to a .NET file script.");
    }

    if (!File.Exists(scriptPath))
    {
        AddFailure($"{scriptPath}: release-backpropagation .NET file script is required.");
    }
    else
    {
        var scriptText = File.ReadAllText(scriptPath);
        // The compare tokens keep the no-op guard: a fast-forwarded release has nothing to merge back and must stay green.
        foreach (var requiredToken in new[] { "#:package CliWrap@", "\"pr\"", "\"new\"", "\"merge\"", "PR_AUTOMATION_PAT", "/compare/", ".ahead_by" })
        {
            if (!scriptText.Contains(requiredToken, StringComparison.Ordinal))
            {
                AddFailure($"{scriptPath}: release-backpropagation script must contain {requiredToken}.");
            }
        }
    }
}

void ValidateAspireAppHostInputContract()
{
    var aspireWorkflows = new[]
    {
        "wf-deploy-k8s-aspire.yml",
        "wf-verify-deploy-k8s-aspire.yml",
    };

    foreach (var workflowName in aspireWorkflows)
    {
        var schemaPath = Path.Combine(repoRoot, "schemas", "workflow-inputs", Path.ChangeExtension(workflowName, ".schema.json"));
        if (!File.Exists(schemaPath))
        {
            continue;
        }

        var schema = ReadWorkflowInputSchema(schemaPath);
        if (!schema.Inputs.TryGetValue("apphost-project", out var appHostProject) || !appHostProject.Required)
        {
            AddFailure($"{schemaPath}: apphost-project must be listed as a required workflow input.");
        }

        if (appHostProject?.HasDefault == true)
        {
            AddFailure($"{schemaPath}: apphost-project must not define a repository-specific default.");
        }
    }
}

void ValidateAspireDeployContract()
{
    var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "wf-deploy-k8s-aspire.yml");
    if (!File.Exists(workflowPath))
    {
        return;
    }

    var workflowText = NormalizeLineEndings(File.ReadAllText(workflowPath));

    // The GHCR login step is asserted structurally, but docker/login-action's major is
    // Renovate-managed, so match it major-agnostically (Regex.Escape each half around @vN).
    var ghcrLoginStepPattern =
        Regex.Escape("      - name: Login to GitHub Container Registry @ ghcr.io\n        uses: docker/login-action")
        + @"@v\d+"
        + Regex.Escape("\n        with:\n          registry: ghcr.io\n          username: ${{ github.actor }}\n          password: ${{ github.token }}\n          logout: true");

    if (!workflowText.Contains("    permissions:\n      contents: read\n      packages: write", StringComparison.Ordinal)
        || !Regex.IsMatch(workflowText, ghcrLoginStepPattern))
    {
        AddFailure($"{workflowPath}: Aspire deploy workflow must request package write access and log in to GHCR before deployment.");
    }

    foreach (var sourceWorkflow in new[] { "wf-deploy-k8s-aspire.yml", "wf-verify-deploy-k8s-aspire.yml" })
    {
        var sourceText = NormalizeLineEndings(File.ReadAllText(Path.Combine(repoRoot, ".github", "workflows", sourceWorkflow)));
        if (!sourceText.Contains("          ref: ${{ inputs.source-ref }}\n          persist-credentials: false", StringComparison.Ordinal))
        {
            AddFailure($"{sourceWorkflow}: selected source-ref must reach the caller checkout without persistent credentials.");
        }
    }

    var loginStep = workflowText.IndexOf("      - name: Login to GitHub Container Registry @ ghcr.io", StringComparison.Ordinal);
    var checkoutStep = workflowText.IndexOf("      - name: Checkout caller @", StringComparison.Ordinal);
    if (loginStep >= 0 && checkoutStep >= 0 && loginStep > checkoutStep)
    {
        AddFailure($"{workflowPath}: Aspire deploy workflow must log in to GHCR at the beginning of the deploy job.");
    }

    ValidateAspireDeployRollbackContract(workflowPath, workflowText);
}

/*
 * Summary:
 *   Pins the guarantees that keep a failed Aspire deployment from leaving a broken environment (ARK-744).
 *
 * Remarks:
 *   `aspire deploy` runs `helm upgrade --install --wait` with a closed argument list, so the rollback lives in the
 *   helm-release-guard action around it. What must not regress:
 *     - the release is recorded before the deploy and guarded after it, on every result, while kube access exists;
 *     - a failed deploy step fails the job (no continue-on-error anywhere on that path);
 *     - the helm shim that adds --timeout is on PATH for the deploy step only;
 *     - the guard collects diagnostics before it rolls back, renders the schema Job before the rollback and applies
 *       it after, and never reads Secrets, release values, or manifests;
 *     - the safe behaviour is the default: callers that pass no new input still get the rollback.
 *   The guard's decisions themselves are exercised by tests/helm-release-guard.cs.
 */
void ValidateAspireDeployRollbackContract(string workflowPath, string workflowText)
{
    const string CaptureStepName = "      - name: Record release state @";
    const string DeployStepName = "      - name: Aspire deploy ";
    const string GuardStepName = "      - name: Verify or roll back release @";
    const string KubeconfigRemovalStepName = "      - name: Remove temporary kubeconfig @";
    const string GuardAction = "uses: ./.ci/arkanis-ci/.github/actions/helm-release-guard";

    var captureStep = StepBlock(CaptureStepName);
    var deployStep = StepBlock(DeployStepName);
    var guardStep = StepBlock(GuardStepName);
    if (captureStep is null || deployStep is null || guardStep is null)
    {
        AddFailure($"{workflowPath}: Aspire deploy workflow must record the release state, deploy, and then verify or roll back the release.");
        return;
    }

    var captureIndex = workflowText.IndexOf(CaptureStepName, StringComparison.Ordinal);
    var deployIndex = workflowText.IndexOf(DeployStepName, StringComparison.Ordinal);
    var guardIndex = workflowText.IndexOf(GuardStepName, StringComparison.Ordinal);
    var kubeconfigRemovalIndex = workflowText.IndexOf(KubeconfigRemovalStepName, StringComparison.Ordinal);
    if (!(captureIndex < deployIndex && deployIndex < guardIndex))
    {
        AddFailure($"{workflowPath}: the release state must be recorded before the Aspire deploy step and guarded after it.");
    }

    if (kubeconfigRemovalIndex >= 0 && guardIndex > kubeconfigRemovalIndex)
    {
        AddFailure($"{workflowPath}: the release guard must run before the temporary kubeconfig is removed, or it cannot roll back.");
    }

    foreach (var (name, step) in new[] { ("Record release state", captureStep), ("Aspire deploy", deployStep), ("Verify or roll back release", guardStep) })
    {
        if (Regex.IsMatch(step, @"(?m)^\s+continue-on-error:"))
        {
            AddFailure($"{workflowPath}: step '{name}' must not set continue-on-error; a failed deployment must fail the job even when the rollback succeeds.");
        }
    }

    if (!captureStep.Contains(GuardAction, StringComparison.Ordinal)
        || !captureStep.Contains("          phase: capture\n", StringComparison.Ordinal)
        || Regex.IsMatch(captureStep, @"(?m)^        if:"))
    {
        AddFailure($"{workflowPath}: the release state must be captured unconditionally with helm-release-guard phase: capture before deploying.");
    }

    if (!deployStep.Contains("        id: deploy\n", StringComparison.Ordinal) || Regex.IsMatch(deployStep, @"(?m)^        if:"))
    {
        AddFailure($"{workflowPath}: the Aspire deploy step must keep 'id: deploy' and no condition so the guard can read its outcome.");
    }

    // Aspire hardcodes its helm arguments; the shim is the only way to bound the wait, and only for this step.
    foreach (var requiredShimLine in new[]
             {
                 "install -m 0755 .ci/arkanis-ci/.github/actions/helm-release-guard/helm-timeout-shim.sh \"${shim_dir}/helm\"",
                 "ARKANIS_REAL_HELM=\"$(command -v helm)\"",
                 "export ARKANIS_HELM_UPGRADE_TIMEOUT=\"$ROLLOUT_TIMEOUT\"",
                 "export PATH=\"${shim_dir}:${PATH}\"",
                 "          ROLLOUT_TIMEOUT: ${{ inputs.rollout-timeout }}",
             })
    {
        if (!deployStep.Contains(requiredShimLine, StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: the Aspire deploy step must put the helm timeout shim on PATH ({requiredShimLine}).");
        }
    }

    if (workflowText.Contains("GITHUB_PATH", StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: the helm shim must stay scoped to the Aspire deploy step; do not write to GITHUB_PATH.");
    }

    if (!guardStep.Contains(GuardAction, StringComparison.Ordinal)
        || !guardStep.Contains("        id: guard\n", StringComparison.Ordinal)
        || !guardStep.Contains("        if: ${{ always() && steps.release-state.outcome != 'skipped' }}\n", StringComparison.Ordinal)
        || !guardStep.Contains("          phase: finalize\n", StringComparison.Ordinal)
        || !guardStep.Contains("          deploy-outcome: ${{ steps.deploy.outcome }}\n", StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: the release guard must run helm-release-guard phase: finalize with always() and the deploy step outcome, so a failed deployment is rolled back.");
    }

    // Exclusive mode (ARK-744): ARKANIS_DEPLOY_EXCLUSIVE is the consumer's licence to apply a breaking migration, so it
    // may only reach the deploy step, and only when the caller opted in AND the capture step confirmed the stop.
    const string ExclusiveGate = "          DEPLOY_EXCLUSIVE: ${{ inputs.exclusive && steps.release-state.outputs.exclusive == 'true' }}\n";
    const string ExclusiveExport = "          if [[ \"$DEPLOY_EXCLUSIVE\" == \"true\" ]]; then\n            export ARKANIS_DEPLOY_EXCLUSIVE=true\n";
    if (!deployStep.Contains(ExclusiveGate, StringComparison.Ordinal) || !deployStep.Contains(ExclusiveExport, StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: the Aspire deploy step must export ARKANIS_DEPLOY_EXCLUSIVE=true only when inputs.exclusive is true and the capture step stopped the release.");
    }

    if (Regex.Count(workflowText, "export ARKANIS_DEPLOY_EXCLUSIVE") != 1
        || Regex.Count(deployStep, "export ARKANIS_DEPLOY_EXCLUSIVE") != 1
        || Regex.IsMatch(workflowText, @"(?m)^\s+ARKANIS_DEPLOY_EXCLUSIVE:")
        || Regex.IsMatch(workflowText, @"(?m)ARKANIS_DEPLOY_EXCLUSIVE.*GITHUB_ENV"))
    {
        AddFailure($"{workflowPath}: ARKANIS_DEPLOY_EXCLUSIVE must be set by the deploy step's conditional export alone, never as an env key or outside that step.");
    }

    foreach (var sharedInput in new[] { "rollout-timeout", "rollback-on-failure", "schema-rollback-cronjob", "helm-release-name", "exclusive" })
    {
        var line = $"          {sharedInput}: ${{{{ inputs.{sharedInput} }}}}\n";
        if (!captureStep.Contains(line, StringComparison.Ordinal) || !guardStep.Contains(line, StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: both helm-release-guard steps must receive inputs.{sharedInput}.");
        }
    }

    if (!workflowText.Contains("            .github/actions/helm-release-guard\n", StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: the platform action checkout must include .github/actions/helm-release-guard.");
    }

    if (Regex.Matches(workflowText, @"(?m)^            artifacts/deploy-report$").Count != 1
        || !workflowText.Contains("\"artifacts/deploy-report\"", StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: the deploy report and failure diagnostics (artifacts/deploy-report) must be uploaded and listed in the artifact manifest.");
    }

    // The schema confirm (ARK-746) only exists after a deployment, so only the finalize step receives its CronJob name.
    if (!guardStep.Contains("          schema-confirm-cronjob: ${{ inputs.schema-confirm-cronjob }}\n", StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: the finalize helm-release-guard step must receive inputs.schema-confirm-cronjob.");
    }

    foreach (var output in new[] { "outcome", "helm-release", "previous-revision", "new-revision", "current-revision", "schema-rollback", "schema-confirm", "failed-resources" })
    {
        if (!workflowText.Contains($"        value: ${{{{ jobs.deploy.outputs.{output} }}}}\n", StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: Aspire deploy workflow must expose the '{output}' output.");
        }
    }

    // Existing callers pass none of the new inputs and must still be protected.
    var inputs = ReadWorkflowInputs(workflowPath);
    foreach (var (inputName, expectedDefault) in new[]
             {
                 ("rollback-on-failure", "boolean:true"),
                 ("rollout-timeout", "string:15m"),
                 ("schema-rollback-cronjob", "string:schema-rollback"),
                 ("schema-confirm-cronjob", "string:schema-confirm"),
                 ("helm-release-name", "string:"),
             })
    {
        if (!inputs.TryGetValue(inputName, out var input) || !string.Equals(NormalizeWorkflowDefault(input), expectedDefault, StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: input {inputName} must default to '{expectedDefault[(expectedDefault.IndexOf(':', StringComparison.Ordinal) + 1)..]}' so callers get the rollback without opting in.");
        }
    }

    // Downtime is never a default: a caller that passes nothing keeps the rolling deploy.
    if (!inputs.TryGetValue("exclusive", out var exclusiveInput) || !string.Equals(NormalizeWorkflowDefault(exclusiveInput), "boolean:false", StringComparison.Ordinal))
    {
        AddFailure($"{workflowPath}: input exclusive must be a boolean defaulting to false; stopping the release is opt-in.");
    }

    // 15m deploy wait + 15m rollback wait + build, push, diagnostics: a smaller job timeout cancels the rollback.
    if (!inputs.TryGetValue("timeout-minutes", out var jobTimeout)
        || !double.TryParse(Convert.ToString(jobTimeout.Default, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var jobTimeoutMinutes)
        || jobTimeoutMinutes < 40)
    {
        AddFailure($"{workflowPath}: timeout-minutes must default to at least 40 so a failed deployment at the default rollout-timeout can still be rolled back.");
    }

    var actionRoot = Path.Combine(repoRoot, ".github", "actions", "helm-release-guard");
    var guardScriptPath = Path.Combine(actionRoot, "helm-release-guard.cs");
    var shimPath = Path.Combine(actionRoot, "helm-timeout-shim.sh");
    foreach (var requiredFile in new[] { Path.Combine(actionRoot, "action.yml"), guardScriptPath, shimPath, Path.Combine(actionRoot, "Directory.Build.props") })
    {
        if (!File.Exists(requiredFile))
        {
            AddFailure($"{requiredFile}: helm-release-guard action file is required by the Aspire deploy workflow.");
        }
    }

    if (File.Exists(shimPath))
    {
        var shimText = NormalizeLineEndings(File.ReadAllText(shimPath));
        if (!shimText.Contains("extra+=(--timeout \"$timeout\")", StringComparison.Ordinal)
            || !shimText.Contains("exec \"$real_helm\" \"$@\" \"${extra[@]}\"", StringComparison.Ordinal)
            || !shimText.Contains("if [[ \"$subcommand\" != \"upgrade\" ]]; then\n  exec \"$real_helm\" \"$@\"", StringComparison.Ordinal))
        {
            AddFailure($"{shimPath}: the helm shim must append --timeout to `helm upgrade` and pass every other invocation through untouched.");
        }

        // Helm rejects --force-conflicts on a client-side release and records a failed revision, so the flag
        // may only ever follow the apply-method check.
        var applyMethodCheck = shimText.IndexOf("\"applyMethod\":\"ssa\"", StringComparison.Ordinal);
        var forceConflicts = shimText.IndexOf("extra+=(--force-conflicts)", StringComparison.Ordinal);
        if (applyMethodCheck < 0 || forceConflicts < applyMethodCheck)
        {
            AddFailure($"{shimPath}: the helm shim must append --force-conflicts only after `helm get metadata` reported a server-side release.");
        }

        if (!shimText.Contains("Delete it", StringComparison.Ordinal) || !shimText.Contains("Aspire.Hosting.Kubernetes hardcodes", StringComparison.Ordinal))
        {
            AddFailure($"{shimPath}: the helm shim must keep the comment explaining why it exists and when to delete it.");
        }
    }

    if (File.Exists(guardScriptPath))
    {
        var guardText = NormalizeLineEndings(File.ReadAllText(guardScriptPath));
        var finalizeStart = guardText.IndexOf("static int FinalizeDeploy(Settings settings)", StringComparison.Ordinal);
        var diagnostics = guardText.IndexOf("CollectDiagnostics(settings, report, release, ns, \"before-rollback\", full: true);", StringComparison.Ordinal);
        var renderSchemaJob = guardText.IndexOf("PrepareSchemaRollback(settings, state, report, ns);", StringComparison.Ordinal);
        var rollback = guardText.IndexOf("HelmRollback(settings, release, ns, target.Revision);", StringComparison.Ordinal);
        var runSchemaJob = guardText.IndexOf("RunSchemaRollback(settings, report, schemaJob, ns);", StringComparison.Ordinal);
        if (finalizeStart < 0 || !(finalizeStart < diagnostics && diagnostics < renderSchemaJob && renderSchemaJob < rollback && rollback < runSchemaJob))
        {
            AddFailure($"{guardScriptPath}: on a failed deployment the guard must collect diagnostics, render the schema rollback Job, roll back, and only then run the Job, in that order.");
        }

        if (!guardText.Contains("if (report.Outcome is not (Outcomes.Deployed or Outcomes.NotAttempted))\n        {\n            return 1;\n        }", StringComparison.Ordinal)
            || !guardText.Contains("return report.SchemaConfirm is SchemaConfirmOutcomes.Failed or SchemaConfirmOutcomes.TimedOut ? 1 : 0;", StringComparison.Ordinal))
        {
            AddFailure($"{guardScriptPath}: the guard must exit non-zero for every outcome except deployed and not-attempted, so a failed deployment cannot end green, and for a failed or timed-out schema confirm.");
        }

        // Schema confirm (ARK-746): exactly one call, inside the verified-deployment branch, before any failure handling;
        // and its Job never receives the deploy start, which is the rollback hook's contract alone.
        var deployedOutcome = guardText.IndexOf("report.Outcome = Outcomes.Deployed;", StringComparison.Ordinal);
        var confirmCall = guardText.IndexOf("RunSchemaConfirm(settings, report, release, ns);", StringComparison.Ordinal);
        var verificationFailure = guardText.IndexOf("Helm reported success but these Deployments are not rolled out", StringComparison.Ordinal);
        var confirmMethod = guardText.IndexOf("static void RunSchemaConfirm(Settings settings, Report report, string release, string ns)", StringComparison.Ordinal);
        var confirmMethodEnd = confirmMethod < 0 ? -1 : guardText.IndexOf("\n    static ", confirmMethod + 1, StringComparison.Ordinal);
        if (Regex.Count(guardText, @"RunSchemaConfirm\(settings, report, release, ns\);") != 1
            || !(finalizeStart < deployedOutcome && deployedOutcome < confirmCall && confirmCall < verificationFailure)
            || confirmMethod < 0 || confirmMethodEnd < 0
            || guardText[confirmMethod..confirmMethodEnd].Contains("InjectDeployStartedAt", StringComparison.Ordinal)
            || !guardText.Contains("FindOlderReleaseTraces(release, ns, out var checkError);", StringComparison.Ordinal))
        {
            AddFailure($"{guardScriptPath}: the schema confirm must run once, only after a verified deployment, after the trace check, and without ARKANIS_DEPLOY_STARTED_AT.");
        }

        if (Regex.IsMatch(guardText, @"""(secret|secrets)""") || Regex.IsMatch(guardText, @"""helm"",\s*\[\s*""get"",\s*""(?!metadata"")") || guardText.Contains("\"--output\", \"yaml\"", StringComparison.Ordinal))
        {
            AddFailure($"{guardScriptPath}: the guard must never read Secrets, release values, or release manifests (`helm get metadata` is the one allowed `helm get`).");
        }

        // The schema hook's only way to tell this attempt's schema changes from an earlier deploy's (docs/deployments.md).
        var startedAtCapture = guardText.IndexOf("DeployStartedAt = DateTime.UtcNow.ToString(DeployStartedAtFormat, CultureInfo.InvariantCulture),", StringComparison.Ordinal);
        var firstClusterRead = guardText.IndexOf("var history = ReadHistory(state.Release, state.Namespace, out var readError);", StringComparison.Ordinal);
        if (!guardText.Contains("public const string DeployStartedAtVariable = \"ARKANIS_DEPLOY_STARTED_AT\";", StringComparison.Ordinal)
            || !guardText.Contains("const string DeployStartedAtFormat = \"yyyy-MM-dd'T'HH:mm:ss'Z'\";", StringComparison.Ordinal)
            || !guardText.Contains("!InjectDeployStartedAt(spec, state.DeployStartedAt)", StringComparison.Ordinal)
            || startedAtCapture < 0 || firstClusterRead < 0 || startedAtCapture > firstClusterRead)
        {
            AddFailure($"{guardScriptPath}: the guard must record the deployment start (RFC 3339 UTC, before any cluster call) and pass it to every schema rollback Job container as ARKANIS_DEPLOY_STARTED_AT.");
        }

        // Exclusive mode: the stop is the capture phase's last act before the deploy may start, a failed stop restores the
        // recorded replicas, and the failure path reverts the schema with the failed release stopped, before the Helm
        // rollback, then restores the replicas after it.
        var captureStart = guardText.IndexOf("static int CaptureState(Settings settings)", StringComparison.Ordinal);
        var cronJobCapture = guardText.IndexOf("state.SchemaCronJobIdentity = ReadCronJobIdentity(settings, state.Namespace);", StringComparison.Ordinal);
        var exclusiveStop = guardText.IndexOf("if (settings.Exclusive && !StopReleaseForExclusiveDeploy(settings, state))", StringComparison.Ordinal);
        var captured = guardText.IndexOf("state.Captured = true;", StringComparison.Ordinal);
        var stopMethod = guardText.IndexOf("static bool StopReleaseForExclusiveDeploy(Settings settings, GuardState state)", StringComparison.Ordinal);
        var stopFailureRestore = guardText.IndexOf("RestoreExclusiveReplicas(settings, exclusive, state.Namespace, onlyWhereZero: false, failed, \"after the failed stop\");", StringComparison.Ordinal);
        var exclusiveSchema = guardText.IndexOf("RunSchemaRollbackBeforeExclusiveRollback(settings, report, schemaJob, release, ns);", StringComparison.Ordinal);
        var restoreAfterRollback = guardText.IndexOf("RestoreExclusiveReplicas(settings, state.Exclusive, state.Namespace, onlyWhereZero: false, stillBroken, \"after the rollback\");", StringComparison.Ordinal);
        var verifyAfterRollback = guardText.IndexOf("VerifyRollouts(settings, ReadWorkloads(release, ns), ns, \"after the rollback\")", StringComparison.Ordinal);
        if (!guardText.Contains("public const string DeployExclusiveVariable = \"ARKANIS_DEPLOY_EXCLUSIVE\";", StringComparison.Ordinal)
            || !(captureStart >= 0 && captureStart < cronJobCapture && cronJobCapture < exclusiveStop && exclusiveStop < captured && captured < finalizeStart)
            || stopMethod < 0 || stopFailureRestore < stopMethod
            || !(renderSchemaJob < exclusiveSchema && exclusiveSchema < rollback && rollback < restoreAfterRollback && restoreAfterRollback < verifyAfterRollback))
        {
            AddFailure($"{guardScriptPath}: exclusive mode must stop the release last in the capture phase, restore the recorded replicas when the stop fails, and on a failed deployment revert the schema before the Helm rollback and restore the replicas after it, before verifying.");
        }

        if (guardText.Contains("#:package", StringComparison.Ordinal))
        {
            AddFailure($"{guardScriptPath}: the guard must not depend on NuGet packages; a rollback must not wait on a package restore.");
        }
    }

    string? StepBlock(string stepNamePrefix)
    {
        var start = workflowText.IndexOf(stepNamePrefix, StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        var end = workflowText.IndexOf("\n      - name: ", start + stepNamePrefix.Length, StringComparison.Ordinal);
        return end < 0 ? workflowText[start..] : workflowText[start..(end + 1)];
    }
}

void ValidateRepositoryPipelineContract()
{
    const string majorTagPlugin = "semantic-release-major-tag";
    const string pinnedMajorTagPlugin = "semantic-release-major-tag@0.3.2";
    var buildWorkflowPath = Path.Combine(repoRoot, ".github", "workflows", "build.yml");
    var releaseWorkflowPath = Path.Combine(repoRoot, ".github", "workflows", "release.yml");
    var releaseConfigPath = Path.Combine(repoRoot, "release.config.cjs");
    var releasePrerequisiteNeedsBlock =
        "needs:\n"
        + "      - selftest\n"
        + "      - typescript-pnpm-lint\n"
        + "      - typescript-pnpm-test\n"
        + "      - typescript-pnpm-build\n"
        + "      - dotnet-library-format\n"
        + "      - dotnet-library-test\n"
        + "      - dotnet-nuget\n"
        + "      - dotnet-container\n"
        + "      - rust-check\n"
        + "      - rust-test\n"
        + "      - rust-container\n";
    var repositoryPrerequisiteWorkflowUses = new[]
    {
        ("platform selftest", "uses: ./.github/workflows/wf-platform-selftest.yml"),
        ("TypeScript pnpm lint fixture", "uses: ./.github/workflows/wf-node-lint.yml"),
        ("TypeScript pnpm test fixture", "uses: ./.github/workflows/wf-node-test.yml"),
        ("TypeScript pnpm build fixture", "uses: ./.github/workflows/wf-node-build.yml"),
        (".NET library format fixture", "uses: ./.github/workflows/wf-dotnet-format.yml"),
        (".NET library test fixture", "uses: ./.github/workflows/wf-dotnet-test.yml"),
        ("NuGet publish verification fixture", "uses: ./.github/workflows/wf-verify-publish-nuget.yml"),
        ("container image publish verification fixture", "uses: ./.github/workflows/wf-verify-publish-container-dotnet.yml"),
        ("Rust check fixture", "uses: ./.github/workflows/wf-rust-check.yml"),
        ("Rust test fixture", "uses: ./.github/workflows/wf-rust-test.yml"),
        ("generic container publish verification fixture", "uses: ./.github/workflows/wf-verify-publish-container-generic.yml"),
    };
    var localDotNetFormatToolSetup =
        "      working-directory: tests/fixtures/mock-projects/dotnet-nuget-library\n"
        + "      solution: Mock.NuGet.Library.slnx\n"
        + "      restore-locked-mode: true\n"
        + "      restore-tools: false\n"
        + "      install-tool: true\n"
        + "      tool-version: 2026.1.4\n";

    if (File.Exists(buildWorkflowPath))
    {
        AddFailure($"{buildWorkflowPath}: release.yml owns platform selftests; remove build.yml.");
    }

    if (!File.Exists(releaseWorkflowPath))
    {
        AddFailure($"{releaseWorkflowPath}: repository release workflow is required.");
    }
    else
    {
        var releaseText = NormalizeLineEndings(File.ReadAllText(releaseWorkflowPath));
        if (!Regex.IsMatch(releaseText, @"(?m)^\s*push:\s*$")
            || !releaseText.Contains("branches: [main]", StringComparison.Ordinal))
        {
            AddFailure($"{releaseWorkflowPath}: release workflow must run on push to main.");
        }

        if (!Regex.IsMatch(releaseText, @"(?m)^\s*pull_request:\s*$")
            || !Regex.IsMatch(releaseText, @"(?m)^\s*workflow_dispatch:\s*$"))
        {
            AddFailure($"{releaseWorkflowPath}: release workflow must run on pull_request and manual dispatch.");
        }

        if (WorkflowDefinesInput(releaseWorkflowPath, "dry-run"))
        {
            AddFailure($"{releaseWorkflowPath}: release workflow must keep PR behavior event-gated instead of adding a dry-run input.");
        }

        foreach (var (name, requiredUse) in repositoryPrerequisiteWorkflowUses)
        {
            if (!releaseText.Contains(requiredUse, StringComparison.Ordinal))
            {
                AddFailure($"{releaseWorkflowPath}: release workflow must call the {name} reusable workflow before semantic-release.");
            }
        }

        var repositoryWorkflowCallCount = Regex.Matches(releaseText, @"(?m)^\s+uses:\s+\./\.github/workflows/wf-[A-Za-z0-9-]+\.yml\s*$").Count;
        var repositoryDefaultRunnerCount = Regex.Matches(releaseText, @"(?m)^\s+runs-on:\s+\$\{\{\s*vars\.RUNNER_DEFAULT\s*\|\|\s*'daedalus'\s*\}\}\s*$").Count;
        var repositorySelfHostedRunnerCount = Regex.Matches(releaseText, @"(?m)^\s+runs-on-self-hosted:\s+true\s*$").Count;
        if (repositoryDefaultRunnerCount != repositoryWorkflowCallCount
            || repositorySelfHostedRunnerCount != repositoryWorkflowCallCount)
        {
            AddFailure($"{releaseWorkflowPath}: every repository workflow call must use RUNNER_DEFAULT with the daedalus fallback and self-hosted runner behavior.");
        }

        if (!releaseText.Contains("uses: ./.github/workflows/wf-verify-release-semantic.yml", StringComparison.Ordinal))
        {
            AddFailure($"{releaseWorkflowPath}: release workflow must call wf-verify-release-semantic.yml for pull requests.");
        }

        if (!releaseText.Contains("uses: ./.github/workflows/wf-verify-release-semantic.yml\n    permissions:\n      contents: write", StringComparison.Ordinal))
        {
            AddFailure($"{releaseWorkflowPath}: semantic-release verification caller must grant contents: write for dry-run tag push verification.");
        }

        if (!releaseText.Contains("uses: ./.github/workflows/wf-release-semantic.yml", StringComparison.Ordinal))
        {
            AddFailure($"{releaseWorkflowPath}: release workflow must call wf-release-semantic.yml.");
        }

        if (Regex.Matches(releaseText, Regex.Escape(releasePrerequisiteNeedsBlock)).Count < 2)
        {
            AddFailure($"{releaseWorkflowPath}: semantic-release verification and publication jobs must depend on all fixture dogfood jobs.");
        }

        if (!releaseText.Contains(localDotNetFormatToolSetup, StringComparison.Ordinal))
        {
            AddFailure($"{releaseWorkflowPath}: local .NET format fixture must install pinned JetBrains tools and diff only the fixture workspace.");
        }

        if (!releaseText.Contains("if: github.event_name == 'pull_request'", StringComparison.Ordinal))
        {
            AddFailure($"{releaseWorkflowPath}: semantic-release verification job must be limited to pull_request events.");
        }

        if (!releaseText.Contains("if: github.event_name != 'pull_request'", StringComparison.Ordinal))
        {
            AddFailure($"{releaseWorkflowPath}: semantic-release publication job must not run on pull_request events.");
        }

        if (!releaseText.Contains(pinnedMajorTagPlugin, StringComparison.Ordinal))
        {
            AddFailure($"{releaseWorkflowPath}: release workflow must install {pinnedMajorTagPlugin} for vN tag updates.");
        }
    }

    if (!File.Exists(releaseConfigPath))
    {
        AddFailure($"{releaseConfigPath}: semantic-release config is required.");
    }
    else
    {
        var releaseConfigText = File.ReadAllText(releaseConfigPath);
        if (releaseConfigText.Contains("@semantic-release/exec", StringComparison.Ordinal))
        {
            AddFailure($"{releaseConfigPath}: @semantic-release/exec is not allowed.");
        }

        if (releaseConfigText.Contains("@semantic-release/npm", StringComparison.Ordinal))
        {
            AddFailure($"{releaseConfigPath}: this platform repository must not publish npm packages.");
        }

        if (!releaseConfigText.Contains("@semantic-release/github", StringComparison.Ordinal))
        {
            AddFailure($"{releaseConfigPath}: semantic-release config must publish GitHub release metadata.");
        }

        if (!releaseConfigText.Contains(majorTagPlugin, StringComparison.Ordinal))
        {
            AddFailure($"{releaseConfigPath}: semantic-release config must create/update vN major version tags with {majorTagPlugin}.");
        }
    }
}

void ValidateStateChangingWorkflowConcurrencyContract()
{
    RequireWorkflowText("wf-release-semantic.yml", "group: release-semantic-${{ inputs.environment-name }}");
    RequireWorkflowText("wf-release-semantic.yml", "cancel-in-progress: false");
    RequireWorkflowText("wf-release-backpropagation.yml", "group: release-backpropagation-${{ inputs.default-branch }}-${{ inputs.release-ref-name }}");
    RequireWorkflowText("wf-release-backpropagation.yml", "cancel-in-progress: false");
    RequireWorkflowText("wf-publish-container-dotnet.yml", "group: publish-container-${{ inputs.environment-name }}-${{ inputs.registry }}-${{ inputs.image }}");
    RequireWorkflowText("wf-publish-container-dotnet.yml", "cancel-in-progress: false");
    RequireWorkflowText("wf-publish-container-generic.yml", "group: publish-container-generic-${{ inputs.environment-name }}-${{ inputs.registry }}-${{ inputs.image }}");
    RequireWorkflowText("wf-publish-container-generic.yml", "cancel-in-progress: false");
    RequireWorkflowText("wf-publish-nuget.yml", "group: publish-nuget-${{ inputs.environment-name }}-${{ inputs.project }}");
    RequireWorkflowText("wf-deploy-k8s-aspire.yml", "group: deploy-k8s-${{ inputs.environment-name }}-${{ inputs.kubernetes-namespace }}");
    RequireWorkflowText("wf-publish-docs-openviking.yml", "group: publish-docs-openviking-${{ github.repository }}-${{ inputs.target-root }}");

    void RequireWorkflowText(string workflowName, string expectedText)
    {
        var workflowPath = Path.Combine(repoRoot, ".github", "workflows", workflowName);
        if (!File.Exists(workflowPath))
        {
            AddFailure($"{workflowPath}: state-changing workflow is required for concurrency contract validation.");
            return;
        }

        var workflowText = NormalizeLineEndings(File.ReadAllText(workflowPath));
        if (!workflowText.Contains(expectedText, StringComparison.Ordinal))
        {
            AddFailure($"{workflowPath}: state-changing workflows must serialize shared release, publish, or deploy side effects with '{expectedText}'.");
        }
    }
}

void ValidateRepositoryMainValidationConcurrencyContract()
{
    // Main-push validation jobs may discard only obsolete queued work.
    // Release publication has a distinct concurrency contract and must never join these groups.
    var releaseWorkflowPath = Path.Combine(repoRoot, ".github", "workflows", "release.yml");
    if (!File.Exists(releaseWorkflowPath))
    {
        AddFailure($"{releaseWorkflowPath}: repository release workflow is required for main validation concurrency validation.");
        return;
    }

    const string mainPushGroupPrefix = "main-validation-${{ github.event_name == 'push' && github.ref == 'refs/heads/main' && 'main' || github.run_id }}-";
    var releaseText = NormalizeLineEndings(File.ReadAllText(releaseWorkflowPath));
    foreach (var jobId in new[]
             {
                 "selftest",
                 "typescript-pnpm-lint",
                 "typescript-pnpm-test",
                 "typescript-pnpm-build",
                 "dotnet-library-format",
                 "dotnet-library-test",
                 "dotnet-nuget",
                 "dotnet-container",
                 "docs-openviking",
             })
    {
        var expectedGroup = Regex.Escape(mainPushGroupPrefix + jobId);
        var jobPattern = $@"(?ms)^  {Regex.Escape(jobId)}:\n(?:(?!^  [A-Za-z0-9-]+:).)*?^    concurrency:\n      group: {expectedGroup}\n      cancel-in-progress: false\s*$";
        if (!Regex.IsMatch(releaseText, jobPattern))
        {
            AddFailure($"{releaseWorkflowPath}: {jobId} must replace only stale pending main-push validation jobs without cancelling running work.");
        }
    }
}

void ValidateLocalActContract()
{
    var actConfigPath = Path.Combine(repoRoot, ".actrc");
    var gitIgnorePath = Path.Combine(repoRoot, ".gitignore");
    var readmePath = Path.Combine(repoRoot, "README.md");
    var actScriptPath = Path.Combine(repoRoot, "scripts", "act-local.ps1");

    var requiredActConfigLines = new[]
    {
        "--container-architecture=linux/amd64",
        "-P ubuntu-latest=ghcr.io/catthehacker/ubuntu:act-latest",
        "--artifact-server-path=.act-artifacts",
        "--pull=false",
    };

    if (!File.Exists(actConfigPath))
    {
        AddFailure($"{actConfigPath}: repo-local act configuration is required.");
    }
    else
    {
        var actConfigText = File.ReadAllText(actConfigPath);
        foreach (var requiredLine in requiredActConfigLines)
        {
            if (!actConfigText.Contains(requiredLine, StringComparison.Ordinal))
            {
                AddFailure($"{actConfigPath}: act config must contain {requiredLine}.");
            }
        }
    }

    if (!File.Exists(gitIgnorePath)
        || !File.ReadAllText(gitIgnorePath).Contains(".act-artifacts/", StringComparison.Ordinal))
    {
        AddFailure($"{gitIgnorePath}: local act artifact output must be ignored.");
    }

    if (!File.Exists(actScriptPath)
        || !File.ReadAllText(actScriptPath).Contains("dockerDesktopLinuxEngine", StringComparison.Ordinal))
    {
        AddFailure($"{actScriptPath}: Windows act launcher must set the Docker Desktop Linux engine pipe.");
    }

    if (!File.Exists(readmePath)
        || !File.ReadAllText(readmePath).Contains("scripts/act-local.ps1", StringComparison.Ordinal))
    {
        AddFailure($"{readmePath}: local validation docs must use the act launcher.");
    }
}

void ValidateCacheOptOutContract(string file, string text, string[] lines, bool isWorkflow)
{
    if (!text.Contains("uses: runs-on/cache@", StringComparison.Ordinal))
    {
        return;
    }

    var enableCacheInput = isWorkflow
        ? ReadWorkflowInputs(file).GetValueOrDefault("enable-cache")
        : ReadActionInputs(file).GetValueOrDefault("enable-cache");

    if (enableCacheInput is null)
    {
        AddFailure($"{file}: runs-on/cache consumers must expose an enable-cache input.");
        return;
    }

    if (isWorkflow)
    {
        if (!string.Equals(NormalizeWorkflowInputType(enableCacheInput.Type), "boolean", StringComparison.Ordinal))
        {
            AddFailure($"{file}: workflow enable-cache input must be boolean.");
        }

        if (!string.Equals(NormalizeWorkflowDefault(enableCacheInput), "boolean:true", StringComparison.Ordinal))
        {
            AddFailure($"{file}: enable-cache should default to true for existing caller compatibility.");
        }
    }
    else if (!string.Equals(NormalizeWorkflowDefault(enableCacheInput), "string:true", StringComparison.Ordinal))
    {
        AddFailure($"{file}: composite enable-cache input should default to \"true\".");
    }

    for (var index = 0; index < lines.Length; index++)
    {
        if (!lines[index].Contains("uses: runs-on/cache@", StringComparison.Ordinal))
        {
            continue;
        }

        var stepStart = index;
        while (stepStart > 0 && !Regex.IsMatch(lines[stepStart], @"^\s*-\s+name:\s*"))
        {
            stepStart--;
        }

        var stepEnd = lines.Length - 1;
        for (var lookAhead = index + 1; lookAhead < lines.Length; lookAhead++)
        {
            if (Regex.IsMatch(lines[lookAhead], @"^\s*-\s+name:\s*"))
            {
                stepEnd = lookAhead - 1;
                break;
            }
        }

        var stepText = string.Join('\n', lines[stepStart..(stepEnd + 1)]);
        var expectedIf = isWorkflow ? "if: inputs.enable-cache" : "if: inputs.enable-cache == 'true'";
        if (!stepText.Contains(expectedIf, StringComparison.Ordinal))
        {
            AddFailure($"{file}:{index + 1}: runs-on/cache step must be gated with '{expectedIf}'.");
        }

        ValidatePersistentNuGetFolderGate(file, text, stepText, index + 1);
    }
}

// A runner that keeps NuGet's default global-packages folder on persistent disk advertises it with
// ARKANIS_PERSISTENT_NUGET_PACKAGES=true (daedalus, ARK-528). There the packages are already present,
// so a NuGet cache step would only download them again and, after a key change or a failed restore,
// re-compress and re-upload the whole folder from every parallel job. Every NuGet cache step must
// therefore be skipped when the detection step reports a persistent folder.
void ValidatePersistentNuGetFolderGate(string file, string text, string stepText, int lineNumber)
{
    if (!stepText.Contains(".nuget/packages", StringComparison.Ordinal))
    {
        return;
    }

    const string Gate = "steps.nuget-folder.outputs.persistent != 'true'";
    if (!stepText.Contains(Gate, StringComparison.Ordinal))
    {
        AddFailure($"{file}:{lineNumber}: NuGet cache step must also be gated with '{Gate}' so runners with a persistent NuGet folder skip it.");
    }

    if (!text.Contains("id: nuget-folder", StringComparison.Ordinal)
        || !text.Contains("ARKANIS_PERSISTENT_NUGET_PACKAGES", StringComparison.Ordinal))
    {
        AddFailure($"{file}: NuGet cache consumers must detect a persistent NuGet folder in a step with 'id: nuget-folder' that reads ARKANIS_PERSISTENT_NUGET_PACKAGES.");
    }
}

Dictionary<string, WorkflowInput> ReadWorkflowInputs(string workflowPath) =>
    ReadWorkflowFile(workflowPath).On?.WorkflowCall?.Inputs ?? new Dictionary<string, WorkflowInput>(StringComparer.Ordinal);

Dictionary<string, WorkflowSecret> ReadWorkflowSecrets(string workflowPath) =>
    ReadWorkflowFile(workflowPath).On?.WorkflowCall?.Secrets ?? new Dictionary<string, WorkflowSecret>(StringComparer.Ordinal);

Dictionary<string, WorkflowInput> ReadActionInputs(string actionPath) =>
    ReadActionFile(actionPath).Inputs ?? new Dictionary<string, WorkflowInput>(StringComparer.Ordinal);

WorkflowFile ReadWorkflowFile(string workflowPath) =>
    ReadYaml<WorkflowFile>(workflowPath);

ActionFile ReadActionFile(string actionPath) =>
    ReadYaml<ActionFile>(actionPath);

T ReadYaml<T>(string path)
{
    var deserializer = new DeserializerBuilder()
        .IgnoreUnmatchedProperties()
        .Build();

    return deserializer.Deserialize<T>(File.ReadAllText(path));
}

WorkflowInputSchema ReadWorkflowInputSchema(string schemaPath)
{
    using var schema = JsonDocument.Parse(File.ReadAllText(schemaPath), new JsonDocumentOptions
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow
    });

    var root = schema.RootElement;
    var required = new HashSet<string>(StringComparer.Ordinal);
    if (root.TryGetProperty("required", out var requiredElement) && requiredElement.ValueKind == JsonValueKind.Array)
    {
        foreach (var item in requiredElement.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { } inputName)
            {
                required.Add(inputName);
            }
        }
    }

    var inputs = new Dictionary<string, SchemaInput>(StringComparer.Ordinal);
    if (!root.TryGetProperty("properties", out var properties) || properties.ValueKind != JsonValueKind.Object)
    {
        return new WorkflowInputSchema(inputs);
    }

    foreach (var property in properties.EnumerateObject())
    {
        var definition = property.Value;
        var hasDefault = definition.TryGetProperty("default", out var defaultElement);
        inputs[property.Name] = new SchemaInput(
            Type: ReadSchemaType(definition),
            Required: required.Contains(property.Name),
            HasDefault: hasDefault,
            DefaultValue: hasDefault ? NormalizeSchemaDefault(defaultElement) : string.Empty,
            DisplayDefault: hasDefault ? FormatSchemaDisplayDefault(defaultElement) : "none");
    }

    return new WorkflowInputSchema(inputs);
}

static string ReadSchemaType(JsonElement definition)
{
    if (!definition.TryGetProperty("type", out var typeElement))
    {
        return "unspecified";
    }

    if (typeElement.ValueKind == JsonValueKind.String)
    {
        return NormalizeSchemaType(typeElement.GetString());
    }

    if (typeElement.ValueKind == JsonValueKind.Array)
    {
        return string.Join("/", typeElement.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => NormalizeSchemaType(item.GetString())));
    }

    return "unspecified";
}

bool WorkflowDefinesInput(string workflowPath, string inputName) =>
    ReadWorkflowInputs(workflowPath).ContainsKey(inputName);

bool WorkflowDefinesSecret(string workflowPath, string secretName) =>
    ReadWorkflowSecrets(workflowPath).TryGetValue(secretName, out var secret) && !secret.Required;

bool ActionDefinesInput(string actionPath, string inputName) =>
    ReadActionInputs(actionPath).ContainsKey(inputName);

static bool InputTypesMatch(string workflowType, string schemaType) =>
    string.Equals(workflowType, schemaType, StringComparison.Ordinal)
    || (string.Equals(workflowType, "number", StringComparison.Ordinal)
        && string.Equals(schemaType, "integer", StringComparison.Ordinal));

static string NormalizeWorkflowInputType(string? type) =>
    string.IsNullOrWhiteSpace(type) ? "unspecified" : type.Trim();

static string NormalizeSchemaType(string? type) =>
    string.IsNullOrWhiteSpace(type) ? "unspecified" : type.Trim();

static string NormalizeWorkflowDefault(WorkflowInput input)
{
    var value = input.Default;
    if (value is null)
    {
        return "missing:";
    }

    var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
    return NormalizeWorkflowInputType(input.Type) switch
    {
        "boolean" when bool.TryParse(text, out var boolValue) => $"boolean:{boolValue.ToString().ToLowerInvariant()}",
        "number" => $"number:{text}",
        "string" => $"string:{text}",
        _ => value switch
        {
            bool boolValue => $"boolean:{boolValue.ToString().ToLowerInvariant()}",
            sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal => $"number:{text}",
            string => $"string:{text}",
            _ => $"object:{text}"
        }
    };
}

static string NormalizeSchemaDefault(JsonElement value) =>
    value.ValueKind switch
    {
        JsonValueKind.String => $"string:{value.GetString()}",
        JsonValueKind.True => "boolean:true",
        JsonValueKind.False => "boolean:false",
        JsonValueKind.Number => $"number:{value.GetRawText()}",
        JsonValueKind.Null => "null:",
        _ => $"object:{value.GetRawText()}"
    };

static string FormatDisplayDefault(object? value) =>
    value switch
    {
        null => "none",
        string stringValue => stringValue,
        bool boolValue => boolValue.ToString().ToLowerInvariant(),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };

static string FormatSchemaDisplayDefault(JsonElement value) =>
    value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => value.GetRawText()
    };

static string NormalizeLineEndings(string text) =>
    text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal);

/*
 * Summary:
 *   Matches a `<owner>/<action>@vN` reference for any major version.
 *
 * Remarks:
 *   Renovate rolls action majors in `uses:` refs (e.g. actions/setup-node@v6 -> @v7).
 *   These contracts assert an action's presence, ordering, and inputs -- never the
 *   specific major -- so they match major-agnostically and let Renovate bump versions
 *   without turning the validator red and blocking the PR. Deliberate pins that couple
 *   code to an exact version (e.g. the actionlint binary ActionlintVersion, whose
 *   fromJSON(toJSON(job)) rationale is documented above) are intentionally NOT matched
 *   this way and stay literal so a bump is surfaced for review.
 */
static bool ContainsActionRef(string text, string action) =>
    Regex.IsMatch(text, Regex.Escape(action) + @"@v\d+");

// Index of the first `uses: <action>@vN` reference (any major), or -1 when absent.
// Used for ordering checks that previously relied on IndexOf of a version-pinned literal.
static int UsesActionRefIndex(string text, string action)
{
    var match = Regex.Match(text, @"uses:\s+" + Regex.Escape(action) + @"@v\d+");
    return match.Success ? match.Index : -1;
}

// Quoted literal value of `<input>:` in the `with:` block of the first `uses: <action>@vN`
// step, or null when the step, the input, or the quoting is missing. Expects LF line endings.
// The `(?!-)` stops the scan at the next `- name:` / `- uses:` so it never reads another step.
static string? ActionWithInput(string text, string action, string input)
{
    var match = Regex.Match(
        text,
        @"uses:\s+" + Regex.Escape(action) + @"@v\d+[^\n]*\n[ \t]+with:[ \t]*\n(?:[ \t]+(?!-)[^\n]*\n)*?[ \t]+"
            + Regex.Escape(input) + @":[ \t]*""(?<value>[^""\n]+)""");
    return match.Success ? match.Groups["value"].Value : null;
}

void ValidateUsesReferences(string file, string[] lines)
{
    for (var index = 0; index < lines.Length; index++)
    {
        var line = lines[index].Split('#', 2)[0];
        var match = Regex.Match(line, @"^\s*uses:\s*(?<target>\S+)");
        if (!match.Success)
        {
            continue;
        }

        var target = match.Groups["target"].Value.Trim('"', '\'');
        if (target.StartsWith("./", StringComparison.Ordinal) || target.StartsWith(@".\", StringComparison.Ordinal))
        {
            continue;
        }

        var refIndex = target.LastIndexOf('@');
        if (refIndex < 0 || refIndex == target.Length - 1)
        {
            AddFailure($"{file}:{index + 1}: external uses reference must include a ref: {target}");
            continue;
        }

        var reference = target[(refIndex + 1)..];
        if (!Regex.IsMatch(reference, @"^v\d+(\.\d+){0,2}([.-][A-Za-z0-9]+)?$"))
        {
            AddFailure($"{file}:{index + 1}: external uses reference should use a version tag, not '{reference}': {target}");
        }
    }
}

async Task RunActionlintWhenAvailableAsync()
{
    var actionlint = FindExecutableOnPath("actionlint");
    if (actionlint is null)
    {
        Console.WriteLine("actionlint not found; skipped actionlint syntax pass.");
        return;
    }

    var result = await Cli.Wrap(actionlint)
        .WithArguments(["-color"])
        .WithValidation(CommandResultValidation.None)
        .ExecuteBufferedAsync();

    Console.Write(result.StandardOutput);
    Console.Error.Write(result.StandardError);

    if (result.ExitCode != 0)
    {
        AddFailure($"actionlint failed with exit code {result.ExitCode}.");
    }
}

async Task ValidateGeneratedWorkflowDocsAsync()
{
    var generatorPath = Path.Combine(repoRoot, "scripts", "generate-docs.cs");
    if (!File.Exists(generatorPath))
    {
        AddFailure($"{generatorPath}: generated workflow docs script is required.");
        return;
    }

    var dotnet = FindExecutableOnPath("dotnet");
    if (dotnet is null)
    {
        AddFailure("dotnet executable is required to check generated workflow docs.");
        return;
    }

    var result = await Cli.Wrap(dotnet)
        .WithArguments(["run", "--file", generatorPath, "--", "--check"])
        .WithValidation(CommandResultValidation.None)
        .ExecuteBufferedAsync();

    Console.Write(result.StandardOutput);
    Console.Error.Write(result.StandardError);

    if (result.ExitCode != 0)
    {
        AddFailure($"generated workflow docs are stale; run `dotnet run --file scripts/generate-docs.cs`.");
    }
}

void AddFailure(string message)
{
    failures.Add(message);
    Console.Error.WriteLine($"ERROR: {message}");
}

static bool IsYamlFile(string path)
{
    var extension = Path.GetExtension(path);
    return string.Equals(extension, ".yml", StringComparison.OrdinalIgnoreCase)
        || string.Equals(extension, ".yaml", StringComparison.OrdinalIgnoreCase);
}

static string FindRepositoryRoot()
{
    var current = new DirectoryInfo(AppContext.BaseDirectory);
    while (current is not null)
    {
        if (IsRepositoryRoot(current))
        {
            return current.FullName;
        }

        current = current.Parent;
    }

    current = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (current is not null)
    {
        if (IsRepositoryRoot(current))
        {
            return current.FullName;
        }

        current = current.Parent;
    }

    throw new InvalidOperationException("Could not locate repository root.");
}

static bool IsRepositoryRoot(DirectoryInfo directory)
{
    var gitPath = Path.Combine(directory.FullName, ".git");
    return Directory.Exists(gitPath) || File.Exists(gitPath);
}

static string? FindExecutableOnPath(string executableName)
{
    var paths = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    var extensions = OperatingSystem.IsWindows()
        ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries)
        : [string.Empty];

    foreach (var path in paths)
    {
        foreach (var extension in extensions)
        {
            var candidate = Path.Combine(path, executableName + extension.ToLowerInvariant());
            if (File.Exists(candidate))
            {
                return candidate;
            }

            candidate = Path.Combine(path, executableName + extension.ToUpperInvariant());
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    return null;
}

sealed class WorkflowFile
{
    [YamlMember(Alias = "on", ApplyNamingConventions = false)]
    public WorkflowTriggers? On { get; set; }
}

sealed class WorkflowTriggers
{
    [YamlMember(Alias = "workflow_call", ApplyNamingConventions = false)]
    public WorkflowCall? WorkflowCall { get; set; }
}

sealed class WorkflowCall
{
    [YamlMember(Alias = "inputs", ApplyNamingConventions = false)]
    public Dictionary<string, WorkflowInput> Inputs { get; set; } = new(StringComparer.Ordinal);

    [YamlMember(Alias = "secrets", ApplyNamingConventions = false)]
    public Dictionary<string, WorkflowSecret> Secrets { get; set; } = new(StringComparer.Ordinal);
}

sealed class ActionFile
{
    [YamlMember(Alias = "inputs", ApplyNamingConventions = false)]
    public Dictionary<string, WorkflowInput> Inputs { get; set; } = new(StringComparer.Ordinal);
}

sealed class WorkflowSecret
{
    [YamlMember(Alias = "required", ApplyNamingConventions = false)]
    public bool Required { get; set; }
}

sealed class WorkflowInput
{
    [YamlMember(Alias = "type", ApplyNamingConventions = false)]
    public string? Type { get; set; }

    [YamlMember(Alias = "required", ApplyNamingConventions = false)]
    public bool Required { get; set; }

    [YamlMember(Alias = "default", ApplyNamingConventions = false)]
    public object? Default { get; set; }

    public bool HasDefault => Default is not null;
}

sealed record WorkflowInputSchema(Dictionary<string, SchemaInput> Inputs);

sealed record SchemaInput(
    string Type,
    bool Required,
    bool HasDefault,
    string DefaultValue,
    string DisplayDefault);
