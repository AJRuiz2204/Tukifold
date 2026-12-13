using System.Globalization;

namespace Tukifold.App;

/// <summary>"1 carpeta" / "3 carpetas" for the Spanish UI texts (#17).</summary>
internal static class Plural
{
    public static string Of(int count, string singular, string plural) =>
        string.Create(CultureInfo.InvariantCulture, $"{count} {(count == 1 ? singular : plural)}");
}
