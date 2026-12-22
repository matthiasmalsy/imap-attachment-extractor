using ImapAttachmentExtractor.Cli;

namespace ImapAttachmentExtractor.Tests.Cli;

public sealed class CommandLineParserTests
{
    [Theory]
    [InlineData("logdebug", "on", AppCommand.LogDebug)]
    [InlineData("logdebug", "off", AppCommand.LogDebug)]
    [InlineData("extensions", "pdf,xml", AppCommand.Extensions)]
    public void TryParse_SettingsCommands_ReturnsTheirArgument(string name, string value, AppCommand expected)
    {
        Assert.True(CommandLineParser.TryParse([name, value], out var command, out var argument));
        Assert.Equal(expected, command);
        Assert.Equal(value, argument);
    }

    [Theory]
    [InlineData("logdebug", "maybe")]
    [InlineData("logdebug", "")]
    [InlineData("extensions", "")]
    public void TryParse_RejectsInvalidSettingsArguments(string name, string value)
    {
        Assert.False(CommandLineParser.TryParse([name, value], out _, out _));
    }

    [Theory]
    [InlineData("setup", AppCommand.Setup)]
    [InlineData("run", AppCommand.Run)]
    [InlineData("install-task", AppCommand.InstallTask)]
    [InlineData("remove-task", AppCommand.RemoveTask)]
    public void TryParse_SupportedCommand_ReturnsCommand(string argument, AppCommand expected)
    {
        Assert.True(CommandLineParser.TryParse([argument], out var actual));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void TryParse_UnknownCommand_ReturnsFalse()
    {
        Assert.False(CommandLineParser.TryParse(["export"], out _));
    }

    [Fact]
    public void TryParse_EmptyArguments_ReturnsFalse()
    {
        Assert.False(CommandLineParser.TryParse([], out _));
    }
}
