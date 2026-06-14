using MHookGpuScreenCap.OCR.Crnn;
using MHookGpuScreenCap.Testing.Configuration;

namespace MHookGpuScreenCap.Testing.Tooling;

public static class OcrPipelineFactory
{
    public static CrnnOcrEngine Create(OcrSettings settings, string settingsDirectory) => new(
        Resolve(settings.ModelPath, settingsDirectory),
        Resolve(settings.DictPath, settingsDirectory),
        settings.MaxThreads);

    public static string Resolve(string path, string settingsDirectory) =>
        Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(settingsDirectory, path));
}
