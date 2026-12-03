namespace Astrix.Core.Models;

public sealed class RectD
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; } = 320;
    public double Height { get; set; } = 280;

    public RectD Clone() => new()
    {
        X = X,
        Y = Y,
        Width = Width,
        Height = Height
    };
}
