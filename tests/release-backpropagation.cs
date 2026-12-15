#!/usr/bin/env -S dotnet --
#:property TargetFramework=net10.0
#:property Nullable=enable
#:property ManagePackageVersionsCentrally=false
#:property RestorePackagesWithLockFile=false

using System.Diagnostics;

/*
 * Summary:
 *   Exercises the release-backpropagation script's decisions without GitHub.
 *
 * Remarks:
 *   Run from the repository root with `dotnet run --file tests/release-backpropagation.cs --no-launch-profile`.
 *   A fake `gh` (a Bash script) sits first on PATH. It answers the compare API with a canned `ahead_by`, answers
 *   the pull request commands with a fixed PR, and appends every invocation to calls.log, so each scenario can
 *   assert both the exit code and which GitHub calls the script made. Linux and macOS only, like the fake.
 */

if (OperatingSystem.IsWindows())
{
    Console.WriteLine("Release backpropagation behavior skipped: the fake gh is a Bash script.");
    return 0;
}

var repoRoot = Directory.GetCurrentDirectory();
var script = Path.Combine(repoRoot, ".github", "actions", "release-backpropagation", "run-backpropagation.cs");
var testRoot = Path.Combine(Path.GetTempPath(), "ci-release-backpropagation-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(testRoot);

const string PrUrl = "https://github.com/ArkanisCorporation/example/pull/42";

try
{
    // ---- Fast-forwarded release: both branches on one commit. No PR, no approval, no auto-merge, green.
    {
        var s = new Scenario(testRoot, "nothing-to-merge");
        s.AheadBy("0");
        // approve defaults to true and no PR_AUTOMATION_PAT is set: a no-op must not need it.
        var result = s.Run(script);
        Check(result.ExitCode == 0, "a release branch with nothing to merge back must end green", result.Log);
        Check(s.Called("api repos/ArkanisCorporation/example/compare/main...release/stable --jq .ahead_by"),
            "the script must compare the default branch with the release branch", s.Calls);
        Check(!s.Called("pr "), "a no-op must not create, approve, or auto-merge a pull request", s.Calls);
        Check(s.Output("pr-url") is null && s.Output("pr-number") is null, "a no-op must leave pr-url and pr-number empty", s.Outputs);
        Check(s.Summary.Contains("Pull request: none", StringComparison.Ordinal), "the step summary must say why no PR exists", s.Summary);
    }

    // ---- Release branch ahead: PR created, approved, auto-merge enabled, outputs set.
    {
        var s = new Scenario(testRoot, "ahead");
        s.AheadBy("2");
        var result = s.Run(script, ("PR_AUTOMATION_PAT", "fixture-not-a-real-token"));
        Check(result.ExitCode == 0, "a release branch with commits to merge back must end green", result.Log);
        Check(s.IndexOfCall("api repos/") < s.IndexOfCall("pr new --base main --head release/stable"),
            "the comparison must run before the PR is created", s.Calls);
        Check(s.Called($"pr review {PrUrl} --approve") && s.Called($"pr merge {PrUrl} --merge --auto"),
            "the PR must be approved and set to auto-merge", s.Calls);
        Check(s.Output("pr-url") == PrUrl && s.Output("pr-number") == "42", "pr-url and pr-number must name the PR", s.Outputs);
        Check(!result.Log.Contains("fixture-not-a-real-token", StringComparison.Ordinal), "the automation token must never be logged", result.Log);
    }

    // ---- Comparison fails, for example a missing branch: red, and no PR attempted.
    {
        var s = new Scenario(testRoot, "compare-fails");
        s.AheadBy("fail");
        var result = s.Run(script);
        Check(result.ExitCode == 1, "a failed comparison must fail the step", result.Log);
        Check(!s.Called("pr "), "a failed comparison must not attempt a PR", s.Calls);
    }

    // ---- Comparison answers something that is not a count: red, not a silent no-op.
    {
        var s = new Scenario(testRoot, "compare-garbled");
        s.AheadBy("null");
        var result = s.Run(script);
        Check(result.ExitCode == 1, "an unreadable comparison must fail the step", result.Log);
        Check(!s.Called("pr "), "an unreadable comparison must not attempt a PR", s.Calls);
    }

    Console.WriteLine("Release backpropagation behavior passed.");
    return 0;
}
finally
{
    Directory.Delete(testRoot, recursive: true);
}

static void Check(bool condition, string message, string detail = "")
{
    if (!condition)
    {
        throw new InvalidOperationException($"{message}: {detail}");
    }
}

sealed class Scenario
{
    // The fake answers `gh api` with the content of ahead-by ("fail" exits 1) and every `gh pr` with PR 42.
    const string FakeGh = """
        #!/usr/bin/env bash
        set -euo pipefail
        echo "$*" >> "$FAKE_GH_DIR/calls.log"
        case "$1 ${2:-}" in
          "api "*)
            value="$(cat "$FAKE_GH_DIR/ahead-by")"
            if [ "$value" = "fail" ]; then echo "gh: Not Found (HTTP 404)" >&2; exit 1; fi
            echo "$value" ;;
          "pr new") echo "https://github.com/ArkanisCorporation/example/pull/42" ;;
          "pr view") echo '{"url":"https://github.com/ArkanisCorporation/example/pull/42","number":42}' ;;
          "pr review"|"pr merge") ;;
          *) echo "fake gh: unexpected call: $*" >&2; exit 99 ;;
        esac
        """;

    readonly string root;

    public Scenario(string testRoot, string name)
    {
        root = Path.Combine(testRoot, name);
        Directory.CreateDirectory(BinDir);
        Directory.CreateDirectory(Workspace);
        var gh = Path.Combine(BinDir, "gh");
        File.WriteAllText(gh, FakeGh.ReplaceLineEndings("\n") + "\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(gh, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    string BinDir => Path.Combine(root, "bin");

    string Workspace => Path.Combine(root, "workspace");

    string OutputPath => Path.Combine(root, "github-output");

    string SummaryPath => Path.Combine(root, "step-summary.md");

    public string Calls => ReadOrEmpty(Path.Combine(root, "calls.log"));

    public string Outputs => ReadOrEmpty(OutputPath);

    public string Summary => ReadOrEmpty(SummaryPath);

    public void AheadBy(string value) => File.WriteAllText(Path.Combine(root, "ahead-by"), value);

    public bool Called(string fragment) => Calls.Contains(fragment, StringComparison.Ordinal);

    public int IndexOfCall(string fragment)
    {
        var index = Calls.IndexOf(fragment, StringComparison.Ordinal);
        return index >= 0 ? index : throw new InvalidOperationException($"expected a call containing '{fragment}': {Calls}");
    }

    public string? Output(string name) =>
        Outputs.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line.StartsWith(name + "=", StringComparison.Ordinal))
            .Select(line => line[(name.Length + 1)..])
            .LastOrDefault();

    // Runs the script the way action.yml does: from outside the repository, with the action inputs as environment.
    public RunResult Run(string script, params (string Name, string Value)[] extra)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = root,
        };
        foreach (var argument in new[] { "run", "--file", script, "--no-launch-profile" })
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["PATH"] = BinDir + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        start.Environment["FAKE_GH_DIR"] = root;
        start.Environment["GITHUB_WORKSPACE"] = Workspace;
        start.Environment["GITHUB_REPOSITORY"] = "ArkanisCorporation/example";
        start.Environment["GITHUB_OUTPUT"] = OutputPath;
        start.Environment["GITHUB_STEP_SUMMARY"] = SummaryPath;
        start.Environment["ACTION_INPUT_NEW_VERSION"] = "1.0.0";
        start.Environment["ACTION_INPUT_RELEASE_REF_NAME"] = "release/stable";
        start.Environment["ACTION_INPUT_DEFAULT_BRANCH"] = "main";
        start.Environment.Remove("PR_AUTOMATION_PAT");
        foreach (var (name, value) in extra)
        {
            start.Environment[name] = value;
        }

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromMinutes(5)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"run-backpropagation.cs did not finish within 5 minutes in {root}.");
        }

        return new RunResult(process.ExitCode, stdout.Result + stderr.Result);
    }

    static string ReadOrEmpty(string path) => File.Exists(path) ? File.ReadAllText(path) : string.Empty;
}

sealed record RunResult(int ExitCode, string Log);
