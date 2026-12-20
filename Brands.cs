namespace SolarEditor;

// Group the brands listed at https://sunwatts.com/solar-panel-brands/.
// Lookup is by manufacturer field only. Model names and source links stay as supplied.
static class PanelBrands
{
    static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase);

    static PanelBrands()
    {
        Add("Aptos Solar", "Aptos", "Aptos Solar Technology", "Aptos Solar Technology LLC");
        Add("AXITEC", "Axitec Solar");
        Add("Canadian Solar", "CSI Solar", "CSI Solar Co Ltd", "Canadian Solar Inc");
        Add("First Solar", "First Solar Inc");
        Add("Hyundai", "Hyundai Solar", "Hyundai Energy Solutions", "HD Hyundai Energy Solutions",
            "HD Hyundai Energy Solutions Co Ltd", "Hyundai Energy Solutions Co Ltd");
        Add("JA Solar", "JASolar");
        Add("Jinko Solar", "JinkoSolar", "Jinko Solar Co Ltd");
        Add("Maxeon", "Maxeon Solar", "Maxeon Solar Technologies Ltd", "SunPower Maxeon");
        Add("Mission Solar", "Mission Solar Energy", "Mission Solar Energy LLC");
        Add("Peimar", "Peimar Solar");
        Add("Phono Solar", "Phono Solar Technology Co Ltd");
        Add("Qcells", "Q Cells", "Q.Cells", "Hanwha Qcells", "Hanwha Q Cells", "Hanwha Q.Cells",
            "Qcells North America", "Hanwha Qcells (Qidong) Co Ltd");
        Add("REC", "REC Solar", "REC Group");
        Add("SEG Solar", "SEG Solar Inc");
        Add("Silfab Solar", "Silfab", "Silfab Solar Inc");
        Add("Solarever USA", "Solarever", "SOLAREVER TECNOLOG A DE AMERICA SA DE CV");
        Add("Sonali Solar", "Sonali", "Sonali Energees", "Sonali Energees USA LLC");
        Add("SunPower", "SunPower Solar", "SunPower Corporation");
        Add("Talesun Solar", "Talesun", "Suzhou Talesun Solar Technologies Co Ltd");
        Add("Trina Solar", "Trina Solar CoLtd");
        Add("Yingli Solar", "Yingli", "Yingli Energy (China)", "Yingli Energy Development Co Ltd");
        Add("ZNShine Solar", "ZNShine", "ZNShine PV-Tech Co Ltd");
    }

    static void Add(string brand, params string[] names)
    {
        Aliases.Add(brand, brand);
        foreach (string name in names) Aliases.Add(name, brand);
    }

    public static string Display(string manufacturer) => Aliases.GetValueOrDefault(manufacturer.Trim(), manufacturer);
    public static bool OnSunWatts(string brand) => Aliases.ContainsKey(brand);

    // An exact brand prefix can precede a model or wattage. REC must not include RECOM.
    public static string? TakeBrand(ref string[] words)
    {
        for (int length = Math.Min(words.Length, 8); length > 0; length--)
        {
            if (!Aliases.TryGetValue(string.Join(" ", words, 0, length), out var brand)) continue;
            words = words[length..];
            return brand;
        }
        return null;
    }
}
