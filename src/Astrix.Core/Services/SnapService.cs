namespace Astrix.Core.Services;

public static class SnapService
{
    public static double Snap(double value, int gridSize)
    {
        if (gridSize <= 1) return value;
        return Math.Round(value / gridSize) * gridSize;
    }

    public static (double X, double Y, double Width, double Height) SnapRect(
        double x, double y, double width, double height, int gridSize)
    {
        return (
            Snap(x, gridSize),
            Snap(y, gridSize),
            Math.Max(gridSize * 4, Snap(width, gridSize)),
            Math.Max(gridSize * 3, Snap(height, gridSize))
        );
    }
}
