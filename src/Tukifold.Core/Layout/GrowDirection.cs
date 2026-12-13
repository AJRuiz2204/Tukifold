namespace Tukifold.Core.Layout;

public enum HorizontalGrowth
{
    Right,
    Left,
}

public enum VerticalGrowth
{
    Down,
    Up,
}

/// <summary>Where the panel extends from the folder cell. The folder cell sits in the opposite corner (ADR 0007).</summary>
public readonly record struct GrowDirection(HorizontalGrowth Horizontal, VerticalGrowth Vertical);
