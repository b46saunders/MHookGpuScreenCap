using MHookGpuScreenCap.Testing.Configuration;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class SettingsLoaderTests
{
    [Fact]
    public void Load_BindsStronglyTypedSettings()
    {
        var directory = Directory.CreateTempSubdirectory("mhook-loader-");
        try
        {
            var path = Path.Combine(directory.FullName, "appsettings.json");
            File.WriteAllText(path, """{"Ocr":{"ModelPath":"model.onnx","DictPath":"dict.txt","MaxThreads":8},"Playback":{"Left":12,"Top":34}}""");

            var settings = SettingsLoader.Load(path);

            Assert.Equal("model.onnx", settings.Ocr.ModelPath);
            Assert.Equal(8, settings.Ocr.MaxThreads);
            Assert.Equal(12, settings.Playback.Left);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
