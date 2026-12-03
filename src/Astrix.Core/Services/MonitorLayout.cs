using Astrix.Core.Models;

namespace Astrix.Core.Services;

public sealed class MonitorInfo
{
    public string Id { get; init; } = "primary";
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public bool IsPrimary { get; init; }
}

public static class MonitorLayout
{
    public static void ClampFenceToMonitors(FenceDefinition fence, IReadOnlyList<MonitorInfo> monitors)
    {
        if (monitors.Count == 0)
        {
            return;
        }

        var target = monitors.FirstOrDefault(m => m.Id == fence.MonitorId)
                     ?? monitors.FirstOrDefault(m => m.IsPrimary)
                     ?? monitors[0];

        fence.MonitorId = target.Id;
        fence.Bounds.Width = Math.Min(fence.Bounds.Width, target.Width - 20);
        fence.Bounds.Height = Math.Min(fence.Bounds.Height, target.Height - 20);
        fence.Bounds.X = Math.Clamp(fence.Bounds.X, target.X + 8, target.X + target.Width - fence.Bounds.Width - 8);
        fence.Bounds.Y = Math.Clamp(fence.Bounds.Y, target.Y + 8, target.Y + target.Height - fence.Bounds.Height - 8);
    }

    public static string? FindMonitorId(double x, double y, IReadOnlyList<MonitorInfo> monitors)
    {
        var hit = monitors.FirstOrDefault(m =>
            x >= m.X && y >= m.Y && x < m.X + m.Width && y < m.Y + m.Height);
        return hit?.Id ?? monitors.FirstOrDefault(m => m.IsPrimary)?.Id;
    }
}
