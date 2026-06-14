using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;
using System.Drawing;

namespace MHookGpuScreenCap.ImageRec;

public sealed class FastTemplateMatcher : IDisposable
{
    private readonly Mat _templateGray;
    private readonly Mat _srcGray;
    private readonly Mat _result;

    private readonly int _tplW;
    private readonly int _tplH;

    public FastTemplateMatcher(string templatePath)
    {
        using Mat img = CvInvoke.Imread(templatePath, ImreadModes.ColorBgr);

        _templateGray = new Mat();
        CvInvoke.CvtColor(img, _templateGray, ColorConversion.Bgr2Gray);

        _tplW = _templateGray.Width;
        _tplH = _templateGray.Height;

        _srcGray = new Mat();
        _result = new Mat(1, 1, DepthType.Cv32F, 1);
    }

    public bool Match(nint bgra, int width, int height, float threshold, out Point matchLocation, out float score)
    {
        matchLocation = default;
        score = 0f;

        Mat srcBgra = new Mat(height, width, DepthType.Cv8U, 4, bgra, width * 4);

        CvInvoke.CvtColor(srcBgra, _srcGray, ColorConversion.Bgra2Gray);

        int resultW = width - _tplW + 1;
        int resultH = height - _tplH + 1;
        if (_result.Width != resultW || _result.Height != resultH)
        {
            _result.Create(resultH, resultW, DepthType.Cv32F, 1);
        }

        CvInvoke.MatchTemplate(_srcGray, _templateGray, _result, TemplateMatchingType.CcoeffNormed);

        double minVal = 0, maxVal = 0;
        Point minLoc = Point.Empty, maxLoc = Point.Empty;

        CvInvoke.MinMaxLoc(_result, ref minVal, ref maxVal, ref minLoc, ref maxLoc);
        score = (float)maxVal;

        srcBgra.Dispose();

        if (score >= threshold)
        {
            matchLocation = maxLoc;
            return true;
        }

        return false;
    }

    public void Dispose()
    {
        _templateGray?.Dispose();
        _srcGray?.Dispose();
        _result?.Dispose();
    }
}
