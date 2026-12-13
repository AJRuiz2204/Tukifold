namespace Tukifold.Core.Layout;

/// <summary>
/// Axis-aligned rectangle. Unit-agnostic: callers must pass every rectangle of one calculation in the same unit
/// (physical pixels of the folder's monitor, or DIP) so the math never mixes scales (R1).
/// </summary>
public readonly record struct GridRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
}
