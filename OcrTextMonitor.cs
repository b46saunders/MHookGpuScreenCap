using MHookGpuScreenCap.OCR;

namespace MHookGpuScreenCap;

public class OcrTextMonitor
{
    private readonly IFrameProvider _frames;
    private readonly IOcrEngine _ocr;

    public OcrTextMonitor(IFrameProvider frames, IOcrEngine ocr)
    {
        _frames = frames;
        _ocr = ocr;
    }

    public async Task<List<TextLine>> RecognizeAsync(string regionKey)
    {
        var frame = _frames.GetFrame(regionKey);

        if (frame.FrameId == Guid.Empty)
        {
            return new List<TextLine>();
        }

        var lines = await _ocr.RecognizeAsync(frame.Buffer, frame.Width, frame.Height);
        return lines;
    }
}
