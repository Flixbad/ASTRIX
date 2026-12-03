namespace Astrix.Core.Models;

public sealed class GlobalFenceDefaults
{
    public int IconSize { get; set; } = 48;
    public double Opacity { get; set; } = 0.92;
    public double GlowStrength { get; set; } = 0.65;
    public bool GhostMode { get; set; }
    public bool UseBlur { get; set; } = true;

    public GlobalFenceDefaults Clone() => new()
    {
        IconSize = IconSize,
        Opacity = Opacity,
        GlowStrength = GlowStrength,
        GhostMode = GhostMode,
        UseBlur = UseBlur
    };

    public void ApplyTo(FenceDefinition fence)
    {
        fence.IconSize = Math.Clamp(IconSize, 32, 96);
        fence.Opacity = Math.Clamp(Opacity, 0.2, 1.0);
        fence.GlowStrength = Math.Clamp(GlowStrength, 0, 1);
        fence.GhostMode = GhostMode;
        fence.UseBlur = UseBlur;
    }
}
