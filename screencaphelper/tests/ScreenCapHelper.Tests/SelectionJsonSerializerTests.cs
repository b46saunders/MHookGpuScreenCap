using ScreenCapHelper.Domain;

namespace ScreenCapHelper.Tests;

public sealed class SelectionJsonSerializerTests
{
    [Fact]
    public void ProducesExactCompactClipboardJson()
    {
        string json = SelectionJsonSerializer.Serialize(new SelectionResult(120, 80, 640, 480));

        Assert.Equal("{\"x\":120,\"y\":80,\"width\":640,\"height\":480}", json);
        Assert.DoesNotContain('\n', json);
        Assert.DoesNotContain('\r', json);
    }
}
