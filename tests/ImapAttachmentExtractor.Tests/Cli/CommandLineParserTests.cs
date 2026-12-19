using ImapAttachmentExtractor.Cli;

namespace ImapAttachmentExtractor.Tests.Cli;

public sealed class CommandLineParserTests
{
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
