using System.Text.Json.Serialization;

namespace Tukifold.Core.Models;

public enum OpenMode
{
    [JsonStringEnumMemberName("doubleClick")] DoubleClick,
}

public enum ThemePreference
{
    [JsonStringEnumMemberName("system")] System,
    [JsonStringEnumMemberName("light")] Light,
    [JsonStringEnumMemberName("dark")] Dark,
}

public sealed record AppSettings
{
    public OpenMode OpenMode { get; set; } = OpenMode.DoubleClick;
    public bool StartWithWindows { get; set; } = true;
    public ThemePreference Theme { get; set; } = ThemePreference.System;
}
