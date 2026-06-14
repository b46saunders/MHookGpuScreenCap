using System.Text;

namespace MHookGpuScreenCap.OCR;

public sealed class TextLine
{
    public string Text { get; set; } = string.Empty;
    public List<float> CharScores { get; set; } = new();
    public float Time { get; set; }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        CharScores.ForEach(x => sb.Append($"{x},"));
        return $"TextLine[Text({Text}),CharScores({sb.ToString()}),Time({Time}ms)]";
    }
}
