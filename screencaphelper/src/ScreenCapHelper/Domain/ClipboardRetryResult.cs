namespace ScreenCapHelper.Domain;

public sealed record ClipboardRetryResult(bool Succeeded, int Attempts, Exception? LastException);
