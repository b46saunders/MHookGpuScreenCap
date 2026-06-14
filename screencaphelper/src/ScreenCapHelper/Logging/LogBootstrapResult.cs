namespace ScreenCapHelper.Logging;

public sealed record LogBootstrapResult(bool Succeeded, string ActiveLogPath, Exception? Exception);
