using Emgu.CV;
using Emgu.CV.CvEnum;
using MHookGpuScreenCap.OCR;

namespace MHookGpuScreenCap.OCR.Crnn;

public sealed class CrnnOcrEngine : IOcrEngine
{
    private readonly CrnnNet _crnnNet;
    private bool _disposed;

    public CrnnOcrEngine(string modelPath, string dictPath, int maxThreads)
    {
        _crnnNet = new CrnnNet();
        _crnnNet.InitModel(modelPath, dictPath, maxThreads);
    }

    public Task<List<TextLine>> RecognizeAsync(byte[] bgraPixels, int width, int height)
    {
        unsafe
        {
            fixed (byte* p = bgraPixels)
            {
                var mat = new Mat(height, width, DepthType.Cv8U, 4, (nint)p, width * 4);

                using Mat bgr = new Mat();
                CvInvoke.CvtColor(mat, bgr, ColorConversion.Bgra2Bgr);

                var lines = _crnnNet.GetTextLines(new List<Mat> { bgr });

                mat.Dispose();

                return Task.FromResult(lines);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _crnnNet.Dispose();
    }
}
