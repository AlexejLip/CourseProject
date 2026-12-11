namespace HomeBuilder.Rendering;

/// <summary>Чистый буфер кадра: пиксели ARGB и Z-буфер, без привязки к UI-фреймворку.</summary>
public sealed class RenderFrameBuffer
{
    public int Width { get; }
    public int Height { get; }
    public int[] Pixels { get; }
    public double[] Depth { get; }

    public RenderFrameBuffer(int width, int height)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        Pixels = new int[Width * Height];
        Depth = new double[Pixels.Length];
    }

    public void Clear(int background = unchecked((int)0xFF17242A))
    {
        Array.Fill(Pixels, background);
        Array.Fill(Depth, double.NegativeInfinity);
    }
}
