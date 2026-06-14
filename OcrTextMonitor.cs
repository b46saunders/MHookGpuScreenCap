using MHookGpuScreenCap.OCR;

namespace MHookGpuScreenCap;

public class OcrTextMonitor
{
    private readonly IFrameProvider _frames;
    private readonly IOcrEngine _ocr;
    private readonly string _regionKey;

    public OcrTextMonitor(IFrameProvider frames, IOcrEngine ocr, string regionKey)
    {
        _frames = frames;
        _ocr = ocr;
        _regionKey = regionKey;
    }

    public async Task<List<TextLine>> RecognizeAsync()
    {
        var frame = _frames.GetFrame(_regionKey);

        if (frame.FrameId == Guid.Empty)
        {
            return new List<TextLine>();
        }

        var lines = await _ocr.RecognizeAsync(frame.Buffer, frame.Width, frame.Height);
        return lines;
    }
}
