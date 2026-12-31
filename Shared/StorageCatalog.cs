namespace SolarEditor;

// Dimensions in mm, in service-face W/H/D order. See STORAGE.md for revision
// choices, exclusions and which terminal assignments are illustrative.
static class StorageCatalog
{
    const string Eg4="https://eg4electronics.com/";
    const string Eg4Docs=Eg4+"wp-content/uploads/";
    const string Pylon="https://en.pylontech.com.cn/profile/upload/2024/09/25/RESS-Installation%20Manual-";
    const string Schneider="https://download.se.com/files?p_Doc_Ref=Acti9_Catalogue_2017&p_File_Ext=.pdf";
    const string MidNite="https://www.midnitesolar.com/";
    public static IEnumerable<DeviceSpec> All=>Batteries().Concat(Breakers()).Append(PortableBox());

    // Numbering distinguishes physical sockets on the same polarity bank.
    // No connection is inferred from a shared role. EG4 48 V pack data
    // jacks are a logical BMS chain, not a CAN / RS485 pinout.
    static string[] Banks(int count,bool positiveFirst=false)
    {
        var ports=new string[2*count];
        for(int i=0;i<count;i++)
        {
            var pin=i==0?"BAT":$"BAT{i+1}";
            ports[i]=pin+(positiveFirst?"+":"-");
            ports[i+count]=pin+(positiveFirst?"-":"+");
        }
        return ports;
    }

    static string[] LinkedBank(int count,bool positiveFirst=false)=>[..Banks(count,positiveFirst),"BMS IN","BMS OUT"];

    static IEnumerable<DeviceSpec> Batteries()
    {
        const DeviceKind battery=DeviceKind.Battery;
        const string rackNotes="Two M8 terminals per polarity. Includes front ears. The chassis is 442 mm wide. See the dimension drawing.";
        const string lifePower=Eg4+"categories/batteries/lifepower4-48v-v2/";
        yield return new("eg4-ll-48",battery,"EG4","LL 48V 100Ah · LCD rack",
            482,155,442,"eg4ll",LinkedBank(2,true),"51.2 V · 100 Ah · 5.12 kWh · LiFePO₄",
            Eg4Docs+"2024/04/EG4-LL-48V-V2-Spec-Sheet-1.pdf#page=3",
            "LL family. V2 dimensions with a photo-based front. Exact revision and stud positions are unconfirmed. The screen is illustrative.",
            Estimated:true,Photo:Eg4+"categories/batteries/eg4-ll-48v-100ah-lithium-iron-phosphate-battery/");
        yield return new("eg4-lp4-48-v2",battery,"EG4","LifePower4 48V V2 · SR-48-100-LP4-IN-02",
            483,154,470,"rack",LinkedBank(2,true),"51.2 V · 100 Ah · 5.12 kWh · LiFePO₄",
            Eg4Docs+"2024/06/EG4-LifePower4-Spec-Sheet.pdf",rackNotes,Photo:lifePower);
        yield return new("eg4-lp4-48-v2-auto",battery,"EG4","LifePower4 48V V2 Auto ID · SR-48-100-LP4-IN-03",
            483,154,470,"rack",LinkedBank(2,true),"51.2 V · 100 Ah · 5.12 kWh · LiFePO₄",
            Eg4Docs+"2025/12/EG4-LifePower4-48V-V2-Auto-ID-BMS-Protocol-SR-48-100-LP4-IN-03-Spec-Sheet.pdf",
            rackNotes,Photo:lifePower);
        yield return new("eg4-lp4-24-v2",battery,"EG4","LifePower4 24V V2 · SR-24-200-LP4-IN-02",
            483,154,470,"rack",Banks(2,true),"25.6 V · 200 Ah · 5.12 kWh · LiFePO₄",
            Eg4Docs+"2024/06/EG4-LifePower4-24V-Battery-Spec-Sheet.pdf",rackNotes,
            Photo:Eg4+"categories/batteries/eg4-lifepower4-24v-v2/");

        yield return new("eg4-wall-100-in",battery,"EG4","WallMount Indoor 100Ah · WM-48-100-IN",
            453,590,193,"wall",LinkedBank(2),"51.2 V · 100 Ah · 5.12 kWh",
            Eg4Docs+"2024/12/100Ah-Indoor-WallMount-User-Manual.pdf",
            "Two Degson connectors per polarity. Manual depth differs from product page. Verify the enclosure revision.",
            Estimated:true,Photo:Eg4+"categories/batteries/eg4-wallmount-indoor-100ah-lithium-battery/");
        yield return new("eg4-wall-280-aw",battery,"EG4","WallMount All Weather 280Ah · WM-48-280-1-AW",
            566,880,232,"wall",LinkedBank(4),"51.2 V · 280 Ah · 14.3 kWh",
            Eg4Docs+"2025/09/EG4-WallMount-All-Weather-Battery-User-Manual.pdf#page=12",
            "Four terminals per polarity. Product page lists 880 mm high, WPOWER-16/280-AW manual lists 916 mm. Check revision.",Estimated:true,
            Photo:Eg4+"categories/batteries/eg4-wallmount-all-weather-battery/");
        yield return new("eg4-wall-314-aw",battery,"EG4","WallMount All Weather 314Ah · WM48314AW",
            550,880,235,"wall",LinkedBank(5),"51.2 V · 314 Ah · 16 kWh",
            Eg4Docs+"2025/04/EG4-Outdoor-314Ah-WallMount-Battery-User-Manual.pdf#page=17",
            "Five connection points per polarity, including the stud. No external conduit box included.",
            Photo:Eg4+"categories/batteries/eg4-wallmount-314ah-all-weather-battery/");
        yield return new("eg4-wall-314-in",battery,"EG4","WallMount Indoor 314Ah",
            460,865,245,"wall",LinkedBank(5),"51.2 V · 314 Ah · 16 kWh",
            Eg4Docs+"2025/10/EG4-WallMount-314Ah-Indoor-Battery-Quick-Start-Guide.pdf#page=16",
            "Four quick connectors and a stud per polarity. See the product overview.",
            Photo:Eg4+"categories/batteries/eg4-wallmount-314ah-indoor-battery/");

        const string pylonNotes="Front terminal banks, two per polarity. Width includes ears. Body depth excludes projecting handles.";
        yield return new("pylontech-us5000",battery,"Pylontech","US5000",
            482.6f,161,420,"rack",Banks(2),"48 V · 4.8 kWh nominal · 4.56 kWh usable",
            Pylon+"US5000%20US5000-B%205PMPA08-00219_V1.0_20240925124144A058.pdf#page=11",
            pylonNotes,Photo:"https://en.pylontech.com.cn/products/c23/134.html");
        yield return new("pylontech-us3000c",battery,"Pylontech","US3000C",
            482.6f,132,420,"rack",Banks(2),"48 V · 3.552 kWh nominal · 3.3744 kWh usable",
            Pylon+"US3000C%205PMPA08-00222_V1.0_20240925124107A057.pdf#page=9",pylonNotes,
            Photo:Pylon+"US3000C%205PMPA08-00222_V1.0_20240925124107A057.pdf#page=1");

        yield return new("deye-rw-f16",battery,"Deye","RW-F16 EU · wheeled version",
            480,830,235,"upright",["BAT+","BAT-"],"51.2 V · 16 kWh nominal · 14.4 kWh usable",
            "https://deyeess.com/wp-content/uploads/2026/02/Deye-ESS-User-Manual-RW-F16-EU-DEEN-With-Wheel-V01.pdf",
            "One logical P+ / P− pair. Body excludes base and hanging board. Wheel and parallel cabling details omitted.",Estimated:true,
            Photo:"https://deyeess.com/product/rw-f16/");
        yield return new("deye-rw-g106",battery,"Deye","RW-G10.6",
            600,750,200,"upright",["BAT+","BAT-"],"51.2 V · 10.64 kWh nominal · 9.58 kWh usable",
            "https://deyeess.com/wp-content/uploads/2025/12/30240301005264_-RW-G10.6-%E4%BD%BF%E7%94%A8%E8%AF%B4%E6%98%8E%E4%B9%A6-DEYE-V02.pdf",
            "One logical P+ / P− pair. Floor configuration. Hanging board and parallel cabling details omitted.",Estimated:true,
            Photo:"https://www.deyeinverter.com/deyeinverter/2025/09/25/rand/1376/%E3%80%90b%E3%80%91battery%20brochure_global%20english_20250925_en.pdf#page=11");

        // Victron Lithium NG specification columns. Convert manufacturer's H/W/D to W/H/D.
        foreach(var (id,volts,ah,w,h,d,energy) in new[]{
            ("128-100","12.8",100,197,235,160,"1.28"), ("128-150","12.8",150,250,205,205,"1.92"),
            ("128-200","12.8",200,341,235,160,"2.56"), ("128-300","12.8",300,447,206,205,"3.84"),
            ("256-100","25.6",100,341,235,160,"2.56"), ("256-200","25.6",200,648,235,162,"5.12"),
            ("256-300","25.6",300,841,206,205,"7.68"), ("512-100","51.2",100,648,235,162,"5.12")})
            yield return new("victron-ng-"+id,battery,"Victron Energy",$"Lithium NG {volts} V / {ah} Ah",
                w,h,d,"post",["BAT+","BAT-"],$"{volts} V · {ah} Ah · {energy} kWh nominal",
                "https://www.victronenergy.com/upload/documents/Datasheet-Lithium-NG-batteries-12%2C8V-25%2C6V-51%2C2V-EN-.pdf#page=2",
                "Two M8 threaded power inserts. Separate BMS required, communication leads omitted.",
                Photo:"https://www.victronenergy.com/batteries/lithium-ng-batteries");

        // V2.2 manual, section 14. Complete towers include BCU and base. HVS and
        // HVM have the same enclosure pitch, different module ratings and limits.
        foreach(var (id,model,height,volts,energy,photo) in new[]{
            ("hvs-51","HVS 5.1",762,"204.8","5.12","-07-1"), ("hvs-77","HVS 7.7",995,"307.2","7.68","-06-1"),
            ("hvs-102","HVS 10.2",1228,"409.6","10.24","-05"), ("hvs-128","HVS 12.8",1461,"512","12.8","-04"),
            ("hvm-83","HVM 8.3",995,"153.6","8.28","-06-1"), ("hvm-110","HVM 11.0",1228,"204.8","11.04","-05"),
            ("hvm-138","HVM 13.8",1461,"256","13.8","-04"), ("hvm-166","HVM 16.6",1694,"307.2","16.56","-03"),
            ("hvm-193","HVM 19.3",1927,"358.4","19.32","-02"), ("hvm-221","HVM 22.1",2160,"409.6","22.08","")})
            yield return new("byd-"+id,battery,"BYD","Battery-Box Premium "+model,585,height,298,"stack",
                ["BAT+","BAT-"],$"{volts} V nominal · {energy} kWh usable · high voltage",
                "https://bydbatterybox.com/uploads/downloads/240819_BYD_Battery-Box_Premium_HVS%26HVM_Operating_Manual_V2.2_EN-66c3074aaaf17.pdf#page=49",
                "Complete tower. One DC pair on the control unit. Check inverter compatibility and BCU revision.",
                Photo:$"https://www.bydbatterybox.com/wp-content/uploads/2020/02/hvlv_7{photo}.png");
    }

    static IEnumerable<DeviceSpec> Breakers()
    {
        const DeviceKind breaker=DeviceKind.Breaker;
        // C60PV-DC has two protected paths. All four external terminals are below
        // the actuator. Do not model the internally bridged paths as four poles.
        foreach(var (id,amps,curve) in new[]{
            (61650,10,"B"),(61658,13,"B"),(61659,15,"B"),(61651,16,"B"),(61652,20,"B"),(61660,25,"B"),
            (61657,8,"B"),(61653,1,"C"),(61654,2,"C"),(61655,3,"C"),(61656,5,"C")})
            yield return new($"schneider-a9n{id}",breaker,"Schneider Electric",$"Acti9 C60PV-DC 2P {curve}{amps} · A9N{id}",
                72,132.7f,77.4f,"din",["DC IN +","DC IN -","DC OUT +","DC OUT -"],
                $"PV · 800 V DC · {amps} A · 2P · curve {curve}",Schneider+"#page=24",
                "Bidirectional PV model. Four bottom connections. + and − show example paths. Dimensions include barriers.",
                Photo:$"https://www.se.com/uk/en/product/A9N{id}/");

        foreach(int amps in new[]{1,2,3,4,5,6,7,8,9,12,15,20,30,40,50,60,63})
            yield return new($"midnite-mnepv{amps}",breaker,"MidNite Solar",$"MNEPV{amps} · polarized",
                13,82.4f,68.1f,"din",["DC IN +","DC OUT +"],$"PV · 150 V DC · {amps} A · 1P",
                MidNite+"productPhoto.php?product_ID=183",
                "Polarized single path. Simulated positive leg. Check actual source marking. Body based on the QY DIN drawing.",
                Estimated:true,Photo:MidNite+"images/products/photos/MNEPV_Lg.jpg");
        foreach(int amps in new[]{175,250})
            yield return new($"midnite-mnedc{amps}",breaker,"MidNite Solar",$"MNEDC{amps} · panel mount",
                38.1f,180.98f,75.38f,"panel",["DC IN +","DC OUT +"],$"Battery · 125 V DC · {amps} A · 1P",
                MidNite+"pdfs/MNEDC175-MNEDC250_specs.pdf#page="+(amps==175?1:2),
                "Upper LINE and lower LOAD studs. Single positive path shown. Case depth excludes projecting studs.",
                Photo:MidNite+"productPhoto.php?product_ID=202");
        foreach(var (part,amps) in new[]{(7181,30),(7182,40),(7183,50),(7184,60),(7185,70),
                                        (7186,80),(7187,100),(7188,120),(7189,150)})
            yield return new($"blue-sea-{part}",breaker,"Blue Sea Systems",$"285-Series {amps} A · {part}",
                48.13f,81.28f,31.5f,"marine",["DC IN +","DC OUT +"],$"Battery · 48 V DC max · {amps} A · 1P",
                "https://d2pyqm2yd3fw2i.cloudfront.net/files/resources/dimensioned_drawing/285-Surface.jpg",
                "Surface mount. Two M6 studs, thermal manual reset. Single positive path shown. Check maximum circuit voltage.",
                Estimated:part!=7187,Photo:$"https://www.bluesea.com/products/{part}");

        // Only the C-curve ratings actually listed for every pole count in the
        // 2017 Acti9 table. The final two digits are a catalog code, not always amps.
        for(int poles=1;poles<=4;poles++)
        foreach(var code in new[]{"16","20","25","32","40","50","63","10","13","06","04","03","02","01","70"})
        {
            var rating=code=="70"?"0.5":code.TrimStart('0');
            var id=$"A9F74{poles}{code}";
            // Schneider publishes different subsets on each regional product site.
            var market=id is "A9F74213" or "A9F74313" or "A9F74413" or "A9F74406" or "A9F74403"?"id":"ae";
            string[] conductors=poles switch {
                1=>["L"],2=>["L","N"],3=>["L1","L2","L3"],_=>["L1","L2","L3","N"]};
            var ports=conductors.Select(n=>"AC IN "+n).Concat(conductors.Select(n=>"AC OUT "+n)).ToArray();
            yield return new("schneider-"+id.ToLowerInvariant(),breaker,"Schneider Electric",
                $"Acti9 iC60N {poles}P C{rating} · {id}",18*poles,94,78.5f,"din",ports,
                $"AC · {rating} A · {poles}P · curve C",Schneider+"#page=8",
                poles is 2 or 4?"All poles protected. N is an example assignment. This device has no dedicated neutral terminal.":
                "All poles protected. IN and OUT show the simulated feed and branch sides.",
                Photo:$"https://www.se.com/{market}/en/product/{id}/");
        }
    }

    static DeviceSpec PortableBox()=>new("daier-pop-4-20a-meter",DeviceKind.Feed,"Daier",
        "POP-4-20A-METER · portable distribution box",240,164,85,"portable-box",
        ["AC IN L","AC IN N","AC IN PE","OUTLET 1","OUTLET 2","OUTLET 3","OUTLET 4"],
        "4 × NEMA 5-20R · 125 V AC · 20 A per receptacle",
        "https://www.daierswitches.com/products/4-outlet-power-distribution-box",
        "Handle, energy meter and four covered sockets. One plug target per socket. Depth units conflict on the product page.",
        Estimated:true,Photo:"https://www.daierswitches.com/cdn/shop/files/POP-4-20A-METER_Portable_4-Outlet_Power_Distribution_Box_with_Energy_Meter.jpg?v=1773627762");
}
