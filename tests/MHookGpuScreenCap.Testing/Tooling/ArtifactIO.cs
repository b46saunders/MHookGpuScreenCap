using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Emgu.CV;
using Emgu.CV.CvEnum;

namespace MHookGpuScreenCap.Testing.Tooling;

public static class ArtifactIO
{
    public static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public static void WriteJson<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, value, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true });
    }

    public static void WriteBgraPng(string path, byte[] pixels, int width, int height)
    {
        if (pixels.Length != checked(width * height * 4)) throw new ArgumentException("BGRA buffer dimensions do not match its length.", nameof(pixels));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var mat = new Mat(height, width, DepthType.Cv8U, 4);
        System.Runtime.InteropServices.Marshal.Copy(pixels, 0, mat.DataPointer, pixels.Length);
        if (!CvInvoke.Imwrite(path, mat)) throw new IOException($"Failed to write PNG '{path}'.");
    }
}
