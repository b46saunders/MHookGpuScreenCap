using Emgu.CV;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace MHookGpuScreenCap.OCR.Crnn;

public static class OcrUtils
{
    /// <summary>
    /// Used in early work, retained for testing.
    /// </summary>
    public static Tensor<float> SubstractMeanNormalize(Mat src, float[] meanVals, float[] normVals)
    {
        int cols = src.Cols;
        int rows = src.Rows;
        int channels = src.NumberOfChannels;
        var srcImg = src.ToImage<Emgu.CV.Structure.Rgb, byte>();
        byte[,,] imgData = srcImg.Data;
        Tensor<float> inputTensor = new DenseTensor<float>(new[] { 1, channels, rows, cols });
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                for (int ch = 0; ch < channels; ch++)
                {
                    var value = imgData[r, c, ch];
                    float data = (float)(value * normVals[ch] - meanVals[ch] * normVals[ch]);
                    inputTensor[0, ch, r, c] = data;
                }
            }
        }

        return inputTensor;
    }

    public static Tensor<float> NormalizeFast(Mat src, float[] mean, float[] norm)
    {
        int rows = src.Rows;
        int cols = src.Cols;
        int total = rows * cols;

        float[] buffer = new float[total * 3];
        Span<byte> s = src.GetRawData();

        float nm0 = norm[0], nm1 = norm[1], nm2 = norm[2];
        float mn0 = mean[0] * nm0;
        float mn1 = mean[1] * nm1;
        float mn2 = mean[2] * nm2;

        for (int i = 0; i < total; i++)
        {
            int idx = i * 3;

            buffer[i]             = s[idx]     * nm0 - mn0;
            buffer[i + total]     = s[idx + 1] * nm1 - mn1;
            buffer[i + total * 2] = s[idx + 2] * nm2 - mn2;
        }

        return new DenseTensor<float>(buffer, new[] { 1, 3, rows, cols });
    }
}
