using MHookGpuScreenCap.Testing.Tooling;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class ToolCommandTests
{
    [Fact]
    public void Parse_GenerateSupportsRepeatedTargetCheckpoints()
    {
        var command = ToolCommand.Parse(["generate", "--spec", "spec.json", "--settings", "settings.json", "--output", "draft", "--checkpoint", "intro", "--checkpoint", "title"]);

        Assert.Equal(ToolCommandKind.Generate, command.Kind);
        Assert.Equal("spec.json", command.SpecPath);
        Assert.Equal(["intro", "title"], command.CheckpointIds);
    }

    [Fact]
    public void Parse_RejectsMissingSpecAndValidateCheckpointFilter()
    {
        Assert.Throws<ToolUsageException>(() => ToolCommand.Parse(["generate"]));
        Assert.Throws<ToolUsageException>(() => ToolCommand.Parse(["validate", "--spec", "spec.json", "--checkpoint", "intro"]));
    }

    [Fact]
    public void Parse_HelpNeedsNoOptions()
    {
        Assert.Equal(ToolCommandKind.Help, ToolCommand.Parse([]).Kind);
        Assert.Equal(ToolCommandKind.Help, ToolCommand.Parse(["--help"]).Kind);
    }
}
