using Exo.Platform.AzureDevOps;

namespace Exo.Platform.UnitTests.AzureDevOps;

public sealed class AzExecutableResolverShould
{
    private const string WindowsPath = @"C:\Windows\system32;""C:\Program Files\Microsoft SDKs\Azure\CLI2\wbin"";C:\tools";

    [Fact]
    public void RunPythonWithUtf8Directly_WhenPythonSitsNextToAzCmd()
    {
        // Arrange
        HashSet<string> files =
        [
            @"C:\Program Files\Microsoft SDKs\Azure\CLI2\wbin\az.cmd",
            @"C:\Program Files\Microsoft SDKs\Azure\CLI2\python.exe",
        ];

        // Act
        var executable = AzExecutableResolver.Resolve(isWindows: true, WindowsPath, files.Contains);

        // Assert
        executable.ShouldNotBeNull();
        executable.FileName.ShouldBe(@"C:\Program Files\Microsoft SDKs\Azure\CLI2\python.exe");
        executable.LeadingArguments.ShouldBe(["-X", "utf8", "-IBm", "azure.cli"]);
        executable.Utf8.ShouldBeTrue();
    }

    [Fact]
    public void FallBackToAzCmd_WhenThereIsNoPythonNextToIt()
    {
        // Arrange
        HashSet<string> files = [@"C:\tools\az.cmd"];

        // Act
        var executable = AzExecutableResolver.Resolve(isWindows: true, WindowsPath, files.Contains);

        // Assert
        executable.ShouldNotBeNull();
        executable.FileName.ShouldBe(@"C:\tools\az.cmd");
        executable.LeadingArguments.ShouldBeEmpty();
        executable.Utf8.ShouldBeFalse();
    }

    [Fact]
    public void UseAzFromThePath_WhenNotOnWindows()
    {
        // Arrange
        HashSet<string> files = ["/opt/homebrew/bin/az"];

        // Act
        var executable = AzExecutableResolver.Resolve(isWindows: false, "/usr/bin:/opt/homebrew/bin", files.Contains);

        // Assert
        executable.ShouldNotBeNull();
        executable.FileName.ShouldBe("/opt/homebrew/bin/az");
        executable.LeadingArguments.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, WindowsPath)]
    [InlineData(true, null)]
    [InlineData(false, "/usr/bin:/bin")]
    public void FindNothing_WhenAzIsNotOnThePath(bool isWindows, string? path)
    {
        // Act
        var executable = AzExecutableResolver.Resolve(isWindows, path, _ => false);

        // Assert
        executable.ShouldBeNull();
    }
}

public sealed class AzRunnerShould
{
    [Fact]
    public async Task ReportAzMissing_WhenNoExecutableIsFound()
    {
        // Arrange
        var runner = new AzRunner(() => null);

        // Act
        var exception = await Should.ThrowAsync<AzureDevOpsException>(
            () => runner.RunAsync(["account", "get-access-token"], TestContext.Current.CancellationToken));

        // Assert
        exception.State.ShouldBe(AzureDevOpsState.AzMissing);
    }

    [Fact]
    public async Task ReportAzMissing_WhenTheExecutableCannotBeStarted()
    {
        // Arrange
        var runner = new AzRunner(() => new AzExecutable(
            Path.Combine(Path.GetTempPath(), "exocode-no-such-az", "az.exe"), [], Utf8: true));

        // Act
        var exception = await Should.ThrowAsync<AzureDevOpsException>(
            () => runner.RunAsync(["account", "get-access-token"], TestContext.Current.CancellationToken));

        // Assert
        exception.State.ShouldBe(AzureDevOpsState.AzMissing);
    }

    [Fact]
    public async Task RefuseToRun_WhenTheCommandWouldWrite()
    {
        // Arrange
        var resolved = false;
        var runner = new AzRunner(() =>
        {
            resolved = true;
            return null;
        });

        // Act
        var exception = await Should.ThrowAsync<AzureDevOpsException>(
            () => runner.RunAsync(["repos", "pr", "update", "--id", "1"], TestContext.Current.CancellationToken));

        // Assert
        exception.State.ShouldBe(AzureDevOpsState.Error);
        resolved.ShouldBeFalse();
    }
}

public sealed class AzCommandGuardShould
{
    public static TheoryData<string[], bool> Commands => new()
    {
        { ["account", "get-access-token", "--resource", "499b84ac-1321-427f-aa17-267ca6975798"], true },
        { ["account", "show"], false },
        { ["repos", "pr", "list", "--status", "active"], false },
        { ["devops", "invoke", "--area", "git", "--http-method", "GET"], false },
        { ["devops", "invoke", "--area", "git"], false },
        { ["devops", "invoke", "--area", "git", "--http-method", "POST"], false },
        { ["devops", "invoke", "--http-method", "GET", "--http-method", "PATCH"], false },
        { ["devops", "invoke", "--http-method"], false },
        { ["repos", "pr", "show", "--id", "1"], false },
        { ["repos", "pr", "update", "--id", "1"], false },
        { ["repos", "pr", "set-vote", "--id", "1"], false },
        { ["login"], false },
        { [], false },
    };

    [Theory]
    [MemberData(nameof(Commands))]
    public void AllowOnlyTheTokenRequest(string[] arguments, bool allowed)
    {
        // Act
        var result = AzCommandGuard.IsReadOnly(arguments);

        // Assert
        result.ShouldBe(allowed);
    }
}

public sealed class AzFailureClassifierShould
{
    [Theory]
    [InlineData("stderr-not-logged-in.txt", AzureDevOpsState.NotLoggedIn)]
    [InlineData("stderr-extension-missing-repos.txt", AzureDevOpsState.ExtensionMissing)]
    [InlineData("stderr-extension-missing-devops.txt", AzureDevOpsState.ExtensionMissing)]
    [InlineData("stderr-unknown-repo.txt", AzureDevOpsState.Error)]
    public void ClassifyRecordedFailures(string fixture, AzureDevOpsState expected)
    {
        // Arrange
        var result = new AzResult(1, "", Fixtures.Read(fixture).Trim());

        // Act
        var exception = AzFailureClassifier.Classify(result);

        // Assert
        exception.State.ShouldBe(expected);
    }

    [Theory]
    [InlineData("ERROR: TF400813: The user 'x' is not authorized to access this resource.", AzureDevOpsState.NotLoggedIn)]
    [InlineData("ERROR: Operation returned a 401 status code.", AzureDevOpsState.NotLoggedIn)]
    [InlineData("Please run 'az login' to setup account.", AzureDevOpsState.NotLoggedIn)]
    [InlineData("Run 'az extension add --name azure-devops'", AzureDevOpsState.ExtensionMissing)]
    [InlineData("ERROR: Something else broke\nmore detail", AzureDevOpsState.Error)]
    public void ClassifyFailures_FromTheirStandardError(string standardError, AzureDevOpsState expected)
    {
        // Act
        var exception = AzFailureClassifier.Classify(new AzResult(1, "", standardError));

        // Assert
        exception.State.ShouldBe(expected);
    }

    [Fact]
    public void ReportMissingExtension_WhenAzAsksToInstallIt()
    {
        // Arrange
        var result = new AzResult(
            1,
            "The command requires the extension azure-devops. Do you want to install it now? (Y/n):",
            "ERROR: EOF when reading a line");

        // Act
        var exception = AzFailureClassifier.Classify(result);

        // Assert
        exception.State.ShouldBe(AzureDevOpsState.ExtensionMissing);
    }

    [Fact]
    public void KeepTheFirstErrorLine_WithoutItsPrefix()
    {
        // Act
        var exception = AzFailureClassifier.Classify(new AzResult(1, "", Fixtures.Read("stderr-unknown-repo.txt")));

        // Assert
        exception.Message.ShouldStartWith("TF401019: The Git repository with name or identifier DoesNotExist.Repo does not exist");
    }

    [Fact]
    public void NameTheExitCode_WhenThereIsNoErrorText()
    {
        // Act
        var exception = AzFailureClassifier.Classify(new AzResult(3, "", ""));

        // Assert
        exception.Message.ShouldBe("az exited with code 3.");
    }
}
