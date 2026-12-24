using System.IO.Compression;

namespace SolarEditor;

static class InverterCatalog
{
    const string Sam = "https://github.com/NatLabRockies/SAM/blob/cba319ded1c32a7f5b3ac76545a29e1f7181d238/deploy/libraries/CEC%20Inverters.csv";
    const string Eg4 = "https://eg4electronics.com/wp-content/uploads/";
    const string Eg6000 = Eg4+"2024/04/EG4-6000XP-Manual.pdf";
    const string Eg18000 = Eg4+"2024/04/EG4-18KPV-12LV-Manual.pdf";
    const string Eg12000 = Eg4+"2024/09/EG4-12000XP-Manual.pdf";
    const string EgFlex = Eg4+"2024/08/FlexBOSS-21-Manual.pdf";
    const string SolArk = "https://www.sol-ark.com/wp-content/uploads/prod-doc/SK140-0003-002-12K-2P-N-EN-Manual-1-1.pdf";
    const string Enphase = "https://enphase.com/download/iq8-and-iq8-microinverters-mc4-connectors-data-sheet";
    const string Solis = "https://www.solisinverters.com/uploads/file/Solis_Manual_S6-EH1P(3-6)K-L-EU_EUR_V1,3(20250630).pdf#page=3";
    const string Goodwe = "https://en.goodwe.com/Ftp/EN/Downloads/Datasheet/GW_ES%20G2_Datasheet-EN.pdf#page=2";
    const string Deye = "https://de.deyeinverter.com/deyeinverter/2024/05/07/instructions_sun-3.6-5k-sg03lp1-eu_240507_de-1.pdf#page=4";
    const string Victron = "https://www.victronenergy.com/media/pg/MultiPlus-II_230V/en/technical-specifications-mp-ii-230v.html";

    public static IEnumerable<DeviceSpec> All => Models().Concat(Ratings());

    // Labels describe power connection roles. Duplicate string pairs on one tracker use A/B.
    // Common busbars are single logical nodes. Only BMS communication ports are simulated.
    static IEnumerable<DeviceSpec> Models()
    {
        const DeviceKind kind = DeviceKind.Inverter;
        yield return new("inv-eg4-6000xp",kind,"EG4","6000XP",457,648,132,"hybrid",
            ["BAT+","BAT-","LOAD L1","LOAD L2","GRID L1","GRID L2","GEN L1","GEN L2","PV1+","PV1-","PV2+","PV2-","N","PE","BMS"],
            "6 kW off-grid · 120/240 V AC · 48 V battery · 2 MPPT, 120–385 V",
            Eg6000+"#page=12",
            "Separate grid and generator inputs. Load output. Separate neutral and earth bars below the terminals. See PDF pp. 12, 19, 20, 23.",
            Photo:Eg6000+"#page=1");
        yield return new("inv-eg4-18kpv",kind,"EG4","18kPV-12LV",520,870,285,"hybrid",
            ["PV1A+","PV1A-","PV1B+","PV1B-","PV2+","PV2-","PV3+","PV3-","BAT+","BAT-",
             "GEN L1","GEN L2","LOAD L1","LOAD L2","GRID L1","GRID L2","PE","N","BAT2+","BAT2-","BMS"],
            "12 kW at 240 V AC · 48 V battery · 3 MPPT, 140–500 V",
            Eg18000+"#page=17",
            "Two string inputs on tracker 1, one each on trackers 2 and 3. Two battery pairs. Common earth connections grouped by role.",
            Photo:Eg18000+"#page=1");
        yield return new("inv-eg4-12000xp",kind,"EG4","12000XP",530,870,150,"hybrid",
            ["BAT+","BAT-","SMART LOAD L1","SMART LOAD L2","LOAD L1","LOAD L2","GEN L1","GEN L2","GRID L1","GRID L2",
             "PV1A+","PV1A-","PV1B+","PV1B-","PV2A+","PV2A-","PV2B+","PV2B-","N","PE"],
            "12 kW battery-only · 120/240 V AC · 48 V battery · 2 MPPT, 120–385 V",
            Eg12000+"#page=19",
            "Off-grid. Two pairs per tracker and a separate smart load port. See the model revision note on PDF p. 4 for PV-assisted output.",
            Photo:Eg12000+"#page=1");
        yield return new("inv-eg4-12kpv",kind,"EG4","12kPV",520,750,285,"hybrid",
            ["PV1A+","PV1A-","PV1B+","PV1B-","PV2A+","PV2A-","PV2B+","PV2B-","BAT+","BAT-",
             "GEN L1","GEN L2","LOAD L1","LOAD L2","GRID L1","GRID L2","PE","N","BMS"],
            "8 kW AC · 120/240 V · 48 V battery · 2 MPPT, 120–500 V",
            Eg4+"2024/09/EG4-12kPV-Wiring-Diagrams.pdf#page=3",
            "Two pairs per tracker. The drawing shows the physical roles. Active ports depend on system configuration.",
            Photo:Eg4+"2024/05/EG4%C2%AE-12kPV-Spec-Sheet.pdf#page=1");
        yield return new("inv-eg4-flexboss21",kind,"EG4","FlexBOSS21",566,773,285,"hybrid",
            ["PV1A+","PV1A-","PV1B+","PV1B-","PV2A+","PV2A-","PV2B+","PV2B-","PV3+","PV3-","BAT+","BAT-",
             "LOAD L1","LOAD L2","GRID L1","GRID L2","PE","N"],
            "16 kW with PV and grid · 12 kW battery-only · 51.2 V battery · 3 MPPT, 120–440 V",
            EgFlex+"#page=24",
            "Two string inputs on each of the first two trackers and one on the third. Battery lugs grouped. No separate generator terminal.",
            Photo:EgFlex+"#page=1");
        yield return new("inv-solark-12k-2p-n",kind,"Sol-Ark","12K-2P-N",450,750,254,"hybrid",
            ["BAT+","BAT-","PV1A+","PV1B+","PV1A-","PV1B-","PV2A+","PV2B+","PV2A-","PV2B-",
             "GRID L2","GRID L1","GEN L2","GEN L1","LOAD L2","LOAD L1","N","PE"],
            "9 kW continuous AC · 48 V battery · 2 MPPT, rated 175–425 V",
            SolArk+"#page=7",
            "Split-phase layout. Two pairs per tracker. See PDF pp. 7, 9 and 16 for the cabinet, rating and array inputs.",
            Photo:SolArk+"#page=1");
        foreach(var kw in new[]{"3","3.6","4.6","5","6"})
            yield return new($"inv-solis-s6-{kw}k-eu",kind,"Solis",$"S6-EH1P{kw}K-L-EU",405,480,205,"hybrid",
                ["PV1+","PV1-","PV2+","PV2-","BAT+","BAT-","AC IN L","AC IN N","AC OUT L","AC OUT N","PE"],
                $"{kw} kW AC · 220/230 V · 42–58 V battery · 2 MPPT, 90–520 V",Solis,
                "AC IN denotes the grid connection. AC OUT denotes the backup connection. Protective earth shown once.",
                Photo:"https://cmsdata.solisinverters.com/uploads/image/20230217/UTbd9ZCeliwXX4cfb1wnq2Vhs6ZMRZyuzIQ8FEnf.png");
        foreach(var (model,kw) in new[]{("3000","3"),("3600","3.68"),("3600M","3.68"),("5000","5"),("5000M","5"),("6000","6"),("6000M","6")})
        {
            bool single=model=="3000";
            string[] pv=single?["PV1+","PV1-"]:["PV1+","PV1-","PV2+","PV2-"];
            yield return new($"inv-goodwe-{model.ToLowerInvariant()}-es-20",kind,"GoodWe",$"GW{model}-ES-20",
                505.9f,434.9f,154.8f,"hybrid",
                [..pv,"BAT+","BAT-","AC IN L","AC IN N","AC OUT L","AC OUT N","PE"],
                $"{kw} kW grid · 48 V battery · {(single?1:2)} MPPT, 60–550 V",Goodwe,
                "ES G2. AC IN is the grid interface, AC OUT is backup. M versions have different battery ratings. Check regional limits.",
                Photo:"https://emea.goodwe.com/Public/Uploads/uploadfile5/images/20251208/ESG2.png");
        }
        foreach(var kw in new[]{"3.6","5"})
            yield return new($"inv-deye-sg03-{kw}k-eu",kind,"Deye",$"SUN-{kw}K-SG03LP1-EU",330,580,232,"hybrid",
                ["BAT+","BAT-","GEN L","GEN N","LOAD L","LOAD N","GRID L","GRID N","PV1+","PV1-","PV2+","PV2-","PE"],
                $"{kw} kW AC · 230 V · 40–60 V battery · 2 MPPT",Deye,
                "Cabinet excludes connectors and brackets. German manual, PDF pp. 4, 45–46. The 5 kW version has a regional derating.",
                Photo:Deye.Replace("#page=4","#page=1"));
        foreach(var kw in new[]{"2","3","3.68","4","4.6","5","6"})
            yield return new($"inv-huawei-{kw}ktl-l1-au",kind,"Huawei",$"SUN2000-{kw}KTL-L1 (AU 2022)",
                365,365,156,"string",["PV1+","PV1-","PV2+","PV2-","BAT+","BAT-","AC OUT L","AC OUT N","PE"],
                $"{kw} kW AC · 220/230/240 V · 2 MPPT, 90–560 V",
                "https://solar.huawei.com/-/media/Solar/attachment/pdf/au/service/residential/SUN2000-2-6KTL-L1-UserManual.pdf#page=19",
                "AU manual issue 06, p. 104 including bracket. Other revisions list different dimensions. Battery interface requires compatible storage.",
                Photo:"https://solar.huawei.com/-/media/Solar/attachment/pdf/eu/datasheet/SUN2000-2_3_3_68_4_4_6_5_6KTL-L1.pdf#page=1");
        foreach(var va in new[]{600,700,800,900,1000})
            yield return new($"inv-hoymiles-hms-{va}-2t",kind,"Hoymiles",$"HMS-{va}-2T (EU)",
                261,180,35.1f,"micro",["PV1+","PV1-","PV2+","PV2-","AC OUT L","AC OUT N","PE"],
                $"{va} VA · 230 V AC · 2 MPPT, 16–60 V",
                "https://www.hoymiles.com/uploadfile/1/202506/53b96847a7.pdf#page=9",
                "Two module inputs. AC trunk connector represented by logical conductors. No battery input.",
                Photo:"https://www.hoymiles.com/uploadfile/1/202506/3e58c1d079.pdf#page=1");
        foreach(var (model,power,mppt) in new[]{("IQ8-60-M-US",240,37),("IQ8PLUS-72-M-US",295,45)})
            yield return new("inv-enphase-"+model.ToLowerInvariant(),kind,"Enphase",model,
                175,212,30.2f,"micro",["PV1+","PV1-","AC OUT L1","AC OUT L2"],
                $"{power} VA continuous · 240 V AC · MPPT 27–{mppt} V",Enphase+"#page=2",
                "Single module, double-insulated. AC cable connector represented by two line roles. Height excludes mounting bracket.",
                Photo:Enphase+"#page=1");
        foreach(var (model,width,height,depth) in new (string,int,int,int)[]{
            ("12/3000/120-32",275,546,147),("24/3000/70-32",268,499,141),("48/3000/35-32",268,499,141),
            ("12/5000/220-50",345,702,152),("24/5000/120-50",330,607,149),("48/5000/70-50",320,565,149),
            ("48/8000/110-100",363,642,206),("48/10000/140-100",363,677,206),("48/15000/200-100",405,810,217)})
        {
            var parts=model.Split('/');
            yield return new("inv-victron-mpii-"+model.Replace('/','-'),kind,"Victron Energy","MultiPlus-II "+model+" 230V",
                width,height,depth,"inverter-charger",
                ["BAT+","BAT-","AC IN L","AC IN N","AC OUT 1 L","AC OUT 1 N","AC OUT 2 L","AC OUT 2 N","PE"],
                $"{parts[1]} VA · 230 V AC · {parts[0]} V battery",Victron,
                "Inverter/charger without PV inputs. The secondary AC output depends on an AC source. Case image represents the family.",
                Photo:"https://www.victronenergy.com/upload/products/MultiPlus-II_nw.png");
        }
    }

    static IEnumerable<DeviceSpec> Ratings()
    {
        // SAM describes electrical operating points. It gives no cabinet dimensions,
        // tracker count or physical terminal map. Empty Ports deliberately requires opt-in.
        using var resource=typeof(InverterCatalog).Assembly.GetManifestResourceStream("SolarEditor.Catalog.Inverters.tsv.gz")
            ?? throw new InvalidDataException("Missing SAM inverter ratings.");
        using var input=new StreamReader(new GZipStream(resource,CompressionMode.Decompress));
        while(input.ReadLine() is string row)
        {
            var c=row.Split('\t');
            if(c.Length!=10)throw new InvalidDataException("Invalid SAM inverter record.");
            var watts=float.Parse(c[3],CultureInfo.InvariantCulture);
            var (width,height,depth,style)=watts switch
            {
                <1000=>(260,190,55,"micro"),
                >=100000=>(1200,1900,750,"central"),
                _=>(500,650,220,"string")
            };
            yield return new(c[0],DeviceKind.Inverter,c[1],c[2],width,height,depth,style,[],
                $"{c[3]} W AC · {c[4]} V AC · {c[5]} V DC nominal · MPPT {c[6]}–{c[7]} V · CEC hybrid {c[8]}",
                Sam+"#L"+c[9],
                "SAM / CEC rating. Illustrative case by power class. Physical size, tracker count and terminal layout unknown.",
                Estimated:true);
        }
    }
}
