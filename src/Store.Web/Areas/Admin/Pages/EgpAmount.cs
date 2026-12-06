using System.Globalization;

namespace Store.Web.Areas.Admin.Pages;

internal static class EgpAmount
{
    public const string ValidationMessage = "Enter an EGP amount from 0 to 10,000,000 with at most two decimal places.";

    public static string Format(long minorUnits) =>
        (minorUnits / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    public static bool TryParse(string? input, out long minorUnits)
    {
        minorUnits = 0;
        if (input is null)
            return false;

        var point = input.IndexOf('.');
        if ((point >= 0 && input.Length - point > 3)
            || !decimal.TryParse(input, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var pounds)
            || pounds is < 0 or > 10_000_000)
            return false;

        minorUnits = (long)(pounds * 100m);
        return true;
    }
}
