using Exo.Platform.Processes;

namespace Exo.Platform.UnitTests.Processes;

public sealed class BrowserCommandShould
{
    private static readonly Uri Address = new("http://127.0.0.1:5123/?token=abc&view=diff");

    private static bool NoFiles(string _) => false;

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(";")]
    public void GiveNothing_WhenTheVariableIsUnsetOrBlank(string? browser) =>
        BrowserCommand.FromVariable(browser, Address, isWindows: true, NoFiles).ShouldBeNull();

    [Fact]
    public void AppendTheAddress_WhenThereIsNoPlaceholder()
    {
        // Act
        var startInfo = BrowserCommand.FromVariable("firefox --new-tab", Address, isWindows: false, NoFiles)!;

        // Assert
        startInfo.FileName.ShouldBe("firefox");
        startInfo.ArgumentList.ShouldBe(["--new-tab", Address.AbsoluteUri]);
        startInfo.UseShellExecute.ShouldBeFalse();
    }

    [Fact]
    public void PutTheAddressInThePlaceholder()
    {
        // Act
        var startInfo = BrowserCommand.FromVariable("open -a Safari --args url=%s --quiet", Address, isWindows: false, NoFiles)!;

        // Assert
        startInfo.FileName.ShouldBe("open");
        startInfo.ArgumentList.ShouldBe(["-a", "Safari", "--args", $"url={Address.AbsoluteUri}", "--quiet"]);
    }

    [Fact]
    public void KeepAQuotedProgramWithSpacesWhole()
    {
        // Act
        var startInfo = BrowserCommand.FromVariable(@"""C:\Program Files\Mozilla Firefox\firefox.exe"" -new-tab", Address, isWindows: true, NoFiles)!;

        // Assert
        startInfo.FileName.ShouldBe(@"C:\Program Files\Mozilla Firefox\firefox.exe");
        startInfo.ArgumentList.ShouldBe(["-new-tab", Address.AbsoluteUri]);
    }

    [Fact]
    public void KeepAnUnquotedProgramWithSpacesWhole_WhenTheFileExists()
    {
        // Arrange
        const string program = @"C:\Program Files\Mozilla Firefox\firefox.exe";

        // Act
        var startInfo = BrowserCommand.FromVariable(program, Address, isWindows: true, path => path == program)!;

        // Assert
        startInfo.FileName.ShouldBe(program);
        startInfo.ArgumentList.ShouldBe([Address.AbsoluteUri]);
    }

    [Fact]
    public void RunABatchFileThroughCmd_WithTheAddressQuoted()
    {
        // Arrange
        const string program = @"C:\Users\First Last\AppData\Local\sesh\sesh-open.cmd";

        // Act
        var startInfo = BrowserCommand.FromVariable(program, Address, isWindows: true, path => path == program)!;

        // Assert
        startInfo.FileName.ShouldBe("cmd.exe");
        startInfo.Arguments.ShouldBe($"/d /s /c \"\"{program}\" \"{Address.AbsoluteUri}\"\"");
    }

    [Fact]
    public void RunABatFileThroughCmd_WithThePlaceholderFilled()
    {
        // Act
        var startInfo = BrowserCommand.FromVariable(@"""C:\tools\open.BAT"" --url %s", Address, isWindows: true, NoFiles)!;

        // Assert
        startInfo.FileName.ShouldBe("cmd.exe");
        startInfo.Arguments.ShouldBe($@"/d /s /c """"C:\tools\open.BAT"" ""--url"" ""{Address.AbsoluteUri}""""");
    }

    [Fact]
    public void RunABatchFileDirectly_OutsideWindows()
    {
        // Act
        var startInfo = BrowserCommand.FromVariable("/opt/open.cmd", Address, isWindows: false, NoFiles)!;

        // Assert
        startInfo.FileName.ShouldBe("/opt/open.cmd");
        startInfo.ArgumentList.ShouldBe([Address.AbsoluteUri]);
    }

    [Theory]
    [InlineData(true, "chrome;firefox", "chrome")]
    [InlineData(false, "chromium:firefox", "chromium")]
    public void UseOnlyTheFirstCommand(bool isWindows, string browser, string expected) =>
        BrowserCommand.FromVariable(browser, Address, isWindows, NoFiles)!.FileName.ShouldBe(expected);

    [Fact]
    public void HonourSingleQuotes_OutsideWindows()
    {
        // Act
        var startInfo = BrowserCommand.FromVariable("open -a 'Google Chrome'", Address, isWindows: false, NoFiles)!;

        // Assert
        startInfo.ArgumentList.ShouldBe(["-a", "Google Chrome", Address.AbsoluteUri]);
    }
}
