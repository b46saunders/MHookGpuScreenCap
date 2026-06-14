using System.Drawing;
using System.Text;
using Emgu.CV;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace MHookGpuScreenCap.OCR.Crnn;

public sealed class CrnnNet : IDisposable
{
    private readonly float[] MeanValues = { 127.5F, 127.5F, 127.5F };
    private readonly float[] NormValues = { 1.0F / 127.5F, 1.0F / 127.5F, 1.0F / 127.5F };
    private const int crnnDstHeight = 48;

    private InferenceSession? _crnnNet;
    private List<string>? _keys;
    private List<string>? _inputNames;
    private bool _disposed;

    public void InitModel(string path, string keysPath, int numThread)
    {
        try
        {
            SessionOptions op = new SessionOptions();
            op.GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_EXTENDED;
            op.LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_VERBOSE;
            op.AppendExecutionProvider_Tensorrt();
            op.AppendExecutionProvider_CUDA();
            op.InterOpNumThreads = numThread;
            op.IntraOpNumThreads = numThread;

            var s = new InferenceSession(path, op);

            _crnnNet = s;
            _inputNames = _crnnNet.InputMetadata.Keys.ToList();
            _keys = InitKeys(keysPath);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message + ex.StackTrace);
            throw;
        }
    }

    private static List<string> InitKeys(string path)
    {
        using StreamReader sr = new StreamReader(path, Encoding.UTF8);
        List<string> keys = new List<string>();
        keys.Add("#");
        string? line;
        while ((line = sr.ReadLine()) != null)
        {
            keys.Add(line);
        }
        keys.Add(" ");
        return keys;
    }

    public List<TextLine> GetTextLines(List<Mat> partImgs)
    {
        if (_crnnNet == null || _keys == null || _inputNames == null)
            throw new InvalidOperationException("CrnnNet has not been initialized. Call InitModel first.");

        List<TextLine> textLines = new List<TextLine>();
        for (int i = 0; i < partImgs.Count; i++)
        {
            var startTicks = DateTime.Now.Ticks;
            var textLine = GetTextLine(partImgs[i]);
            var endTicks = DateTime.Now.Ticks;
            var crnnTime = (endTicks - startTicks) / 10000F;
            textLine.Time = crnnTime;
            textLines.Add(textLine);
        }
        return textLines;
    }

    private TextLine GetTextLine(Mat src)
    {
        TextLine textLine = new TextLine();

        var totalStart = DateTime.Now.Ticks;

        float scale = (float)crnnDstHeight / (float)src.Rows;
        int dstWidth = (int)((float)src.Cols * scale);

        Mat srcResize = new Mat();
        CvInvoke.Resize(src, srcResize, new Size(dstWidth, crnnDstHeight));

        Tensor<float> inputTensors = OcrUtils.NormalizeFast(srcResize, MeanValues, NormValues);

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(_inputNames![0], inputTensors)
        };

        try
        {
            using (IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results = _crnnNet!.Run(inputs))
            {
                var resultsArray = results.ToArray();
                var dimensions = resultsArray[0].AsTensor<float>().Dimensions;
                float[] outputData = resultsArray[0].AsEnumerable<float>().ToArray();

                var tl = ScoreToTextLine(outputData, dimensions[1], dimensions[2]);
                return tl;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message + ex.StackTrace);
        }

        return textLine;
    }

    private TextLine ScoreToTextLine(float[] srcData, int h, int w)
    {
        StringBuilder sb = new StringBuilder();
        TextLine textLine = new TextLine();

        int lastIndex = 0;
        List<float> scores = new List<float>();

        for (int i = 0; i < h; i++)
        {
            int maxIndex = 0;
            float maxValue = -1000F;
            for (int j = 0; j < w; j++)
            {
                int idx = i * w + j;
                if (srcData[idx] > maxValue)
                {
                    maxIndex = j;
                    maxValue = srcData[idx];
                }
            }

            if (maxIndex > 0 && maxIndex < _keys!.Count && (!(i > 0 && maxIndex == lastIndex)))
            {
                scores.Add(maxValue);
                sb.Append(_keys[maxIndex]);
            }
            lastIndex = maxIndex;
        }
        textLine.Text = sb.ToString();
        textLine.CharScores = scores;
        return textLine;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _crnnNet?.Dispose();
        _crnnNet = null;
    }
}
