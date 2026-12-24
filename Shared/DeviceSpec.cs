namespace SolarEditor;

enum DeviceKind { Inverter, Battery, Breaker, Feed, Appliance, BatteryRack }

// Body dimensions in mm. A catalog rating alone never establishes terminal layout.
record DeviceSpec(string Id, DeviceKind Kind, string Brand, string Model,
    float WidthMm, float HeightMm, float DepthMm, string Style, string[] Ports,
    string Specs, string Source, string Notes, bool Estimated=false, string? Photo=null);
