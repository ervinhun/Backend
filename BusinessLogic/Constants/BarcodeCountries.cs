namespace BusinessLogic.Constants;

/// <summary>
/// The countries a barcode database can be built for (Europe, as in the app's feature flag country list):
/// ISO 3166-1 alpha-2 code to English name. Open Food Facts tags a product's country as "en:" plus this name,
/// lower case, with hyphens for spaces.
/// </summary>
public static class BarcodeCountries
{
    public static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<
        string,
        string
    >
    {
        ["AL"] = "Albania",
        ["AD"] = "Andorra",
        ["AT"] = "Austria",
        ["BY"] = "Belarus",
        ["BE"] = "Belgium",
        ["BA"] = "Bosnia and Herzegovina",
        ["BG"] = "Bulgaria",
        ["HR"] = "Croatia",
        ["CY"] = "Cyprus",
        ["CZ"] = "Czech Republic",
        ["DK"] = "Denmark",
        ["EE"] = "Estonia",
        ["FI"] = "Finland",
        ["FR"] = "France",
        ["DE"] = "Germany",
        ["GR"] = "Greece",
        ["HU"] = "Hungary",
        ["IS"] = "Iceland",
        ["IE"] = "Ireland",
        ["IT"] = "Italy",
        ["XK"] = "Kosovo",
        ["LV"] = "Latvia",
        ["LI"] = "Liechtenstein",
        ["LT"] = "Lithuania",
        ["LU"] = "Luxembourg",
        ["MT"] = "Malta",
        ["MD"] = "Moldova",
        ["MC"] = "Monaco",
        ["ME"] = "Montenegro",
        ["NL"] = "Netherlands",
        ["MK"] = "North Macedonia",
        ["NO"] = "Norway",
        ["PL"] = "Poland",
        ["PT"] = "Portugal",
        ["RO"] = "Romania",
        ["RU"] = "Russia",
        ["SM"] = "San Marino",
        ["RS"] = "Serbia",
        ["SK"] = "Slovakia",
        ["SI"] = "Slovenia",
        ["ES"] = "Spain",
        ["SE"] = "Sweden",
        ["CH"] = "Switzerland",
        ["TR"] = "Turkey",
        ["UA"] = "Ukraine",
        ["GB"] = "United Kingdom",
        ["VA"] = "Vatican City",
    };

    /// <summary>The tag Open Food Facts puts in <c>countries_tags</c> for a country, e.g. "en:czech-republic".</summary>
    public static string OpenFoodFactsTag(string name) =>
        "en:" + name.ToLowerInvariant().Replace(' ', '-');
}
