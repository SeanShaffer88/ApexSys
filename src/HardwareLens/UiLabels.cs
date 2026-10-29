using System.Globalization;

namespace HardwareLens;

public static class UiLabels
{
    // UI formatting only: internal inventory/category keys retain their original spelling.
    public static string Header(string label) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(label);
}
