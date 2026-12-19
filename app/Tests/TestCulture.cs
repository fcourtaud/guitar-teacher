using System.Globalization;
using System.Runtime.CompilerServices;

namespace GuitarTeacher.Tests;

/// <summary>
/// Lot 22: the tests read the French texts (the neutral resources) and French number formats,
/// whatever the language of the machine (the CI runner is in English).
/// </summary>
internal static class TestCulture
{
    [ModuleInitializer]
    internal static void UseFrench()
    {
        var french = CultureInfo.GetCultureInfo("fr-FR");
        CultureInfo.DefaultThreadCurrentCulture = french;
        CultureInfo.DefaultThreadCurrentUICulture = french;
        CultureInfo.CurrentCulture = french;
        CultureInfo.CurrentUICulture = french;
    }
}
