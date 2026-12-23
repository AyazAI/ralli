using System.Globalization;

namespace Ralli.Core;

public static class Units
{
    /// <summary>Centimetres to the millimetre (seams more finely), or inches to the nearest eighth, which is what rulers show.</summary>
    public static string Format(double cm, bool inches)
    {
        if (!inches)
        {
            return cm.ToString(cm < 1 ? "0.##" : "0.#", CultureInfo.InvariantCulture) + " cm";
        }
        var eighths = (int)Math.Round(cm / 2.54 * 8, MidpointRounding.AwayFromZero);
        var (whole, part) = (eighths / 8, eighths % 8);
        var fraction = part switch { 0 => "", 1 => "⅛", 2 => "¼", 3 => "⅜", 4 => "½", 5 => "⅝", 6 => "¾", _ => "⅞" };
        return (whole > 0 || part == 0 ? whole.ToString(CultureInfo.InvariantCulture) : "") + fraction + " in";
    }

    public static string Pair(double widthCm, double heightCm, bool inches) =>
        Format(widthCm, inches).Split(' ')[0] + " × " + Format(heightCm, inches);
}
