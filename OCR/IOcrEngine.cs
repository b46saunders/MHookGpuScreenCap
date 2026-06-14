namespace MHookGpuScreenCap.OCR;

public interface IOcrEngine : IDisposable
{
    Task<List<TextLine>> RecognizeAsync(byte[] bgraPixels, int width, int height);
}
