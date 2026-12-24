# Household appliances

The [appliance catalog](Shared/Appliances.cs) adds eleven electrical loads and one extension to the equipment board. A **PLUG** represents a complete mains connector. On the model it is picked at the visible end of the appliance lead. The other end connects to a compatible **OUTLET** in the simulator. The extension has one of each.

For the fixed values below, switch **Power variation** off. To see the effect of changing a load, connect the Air King fan to a powered distribution box and switch it on. Its simulated demand is 85 W. Switching on the Mac mini as well increases the pair’s demand to 150 W. That pair would use 150 Wh in an uninterrupted simulated hour, before system losses.

## Cooling, heating and workshop loads

Open **Appliance practice**. Click a device name in **Power** to inspect it. Drag the plug from an appliance to a compatible outlet. The heater and both cooling units require direct outlets in the simulation. The heater and sander have two blades. The mini-split’s indoor head and outdoor unit move together, with one cord at the outdoor end. The heater and mini-split start with a six-foot cable limit when no custom cut length is set.

With **Power variation** on, the window AC alternates between seven minutes of cooling and three of fan-only operation. The mini-split modulates between 44% and 100% of nominal input. The sander draws 60% to 100% as the modeled workload changes. The heater varies by up to 1.5% around the selected setting. These are repeatable simulation profiles. Temperature displays are illustrative. The editor does not model room temperature, compressor starting surge or tool stall.

## Trying the service outlets

On either the **RV power box** or **Home panel with outlet sidecar**, the first two modeled outlets accept the ordinary 120 V household plugs. Try the **TT-30 shore cord** at outlet 3 and the **Explorer** at outlet 4. The board rejects a plug on the wrong socket and rejects both large plugs on the 5-15 extension. These outlet numbers describe the editor’s two sample panels.

| Load | Plug and socket | Demand model |
| --- | --- | --- |
| TT-30 cord | TT-30P and TT-30R | A single 120 V leg supplies an illustrative 10 A load. The 30 A connector rating describes the hardware. |
| Explorer | 14-50P and 14-50R | The simulated vehicle draws 24 A across both legs at 240 V. The 5,760 W total counts once in the meter. |

## Demand and references

Each on-state represents one operating condition. Actual demand can vary with settings, time, temperature and workload. Dimensions are displayed width × height × depth in millimeters.

| Item | Active input | Dimensions | Evidence and assumptions |
| --- | ---: | --- | --- |
| LG LW8016ER | 660 W | 496.9 × 314.3 × 492.1 | [LG specifications](https://www.lg.com/us/support/products/documents/SpecSheet_LW8016ER.pdf) list the cooling input separately from 8,000 BTU/h of thermal capacity. |
| Zone Air ZDIY-MK1-9I + 9O | 692 W estimated | Indoor 927.1 × 304.8 × 193.7, outdoor 809.6 × 549.3 × 304.8 | [Zone Air specifications](https://zone-air.com/spec-sheets/zone-air-9k-btu-115v-mini-split-spec-sheet.pdf) give 9,000 BTU/h and EER2 13. Their ratio estimates electrical input in cooling mode. The [optional cord](https://zone-air.com/products/zone-9k-btu-115v-mini-split/) is modeled. |
| Vornado VH2 | 750 or 1,500 W | 299.7 × 302.3 × 241.3 | [Vornado specifications](https://vornado.com/products/vh2-whole-room-heater) give the two heat levels, polarized plug and cord length. Click the heat selector or use the sidebar. |
| Makita BO4556 | 200 W estimated | 112 × 141 × 131 | The [US product](https://makitatools.com/products/details/BO4556) lists a 2 A motor. The estimate uses the same model’s continuous input from [Makita Singapore](https://makita.com.sg/wp-content/uploads/2024/02/General-Catalogue-2023_24_MSG.pdf#page=78). The dust bag is omitted. |
| Air King 9212 | 85 W | 393.7 × 419.1 × 215.9 | The [fan specification](https://www.airkinglimited.com/wp-content/uploads/2020/09/9212Spec1.pdf) gives 85 W on high, 76 W on medium and 64 W on low. The simulation uses high. The [product photo](https://www.airkinglimited.com/wp-content/uploads/2020/09/9212_Enviro1000.jpg) shows the floor stand and guard. |
| Panasonic NN-SN67KS | 1,480 W | 525 × 310 × 401 | [Panasonic’s specifications](https://help.na.panasonic.com/answers/features-and-specifications-microwave-oven-nn-sn67ks/) distinguish the 1,480 W electrical input from the 1,200 W cooking output. The [manual](https://help.na.panasonic.com/wp-content/uploads/2023/02/NNSN65_SN66_SN67_F0003CA10AP_ENG.pdf#page=10) illustrates the keypad. The display is illustrative. |
| Apple Mac mini M4 | 65 W | 127 × 50 × 127 | [Apple’s AC measurements](https://support.apple.com/en-us/103253) give 65 W maximum and 4 W idle for the 2024 M4 with 16 GB of memory and 256 GB of storage. The model represents that measured peak. The [family specification](https://support.apple.com/en-us/121555) lists a separate 155 W maximum continuous rating. An external monitor would be another load. |
| Lectron Level 1 Wi-Fi J1772 | 1,440 W | 220 × 360 × 100, estimated | [Lectron](https://ev-lectron.com/products/lectron-portable-level-1-j1772-ev-charger-wifi-with-app-control-120v-12-amp-nema-5-15-16-ft-cord) lists 120 V and 12 A. This scenario assumes an attached car and unity power factor. The [charging unit](https://ev-lectron.com/cdn/shop/files/2_816228b6-2083-4e35-be71-038185020863_700x700.png?v=1796188446), handle and folded vehicle lead share a display envelope. The car and charging curve are omitted. |
| Lectron Explorer Level 2 J1772 | 5,760 W | 220 × 360 × 100, estimated | This [12–24 A Explorer](https://ev-lectron.com/products/lectron-portable-level-1-2-j1772-ev-charger-adjustable-current-120v-240v-nema-5-15-14-51?variant=43113189605422) is SKU LECHGL1/2J1772-12/24AUS. The preset fixes the adjustable unit at 24 A with the 14-50 plug. Lectron lists 5.7 kW. The simulation multiplies 240 V by 24 A at unity power factor. The [variant photo](https://cdn.shopify.com/s/files/1/2948/6296/files/MainImage_b8ee25b4-bcb9-4834-be7a-6f18ba773fd0.jpg?v=1790719628) shows the portable hardware. |
| TT-30 shore cord | 1,200 W | 116 × 116 × 142 | The cord and demand are illustrative. Leviton’s [830-E plug](https://leviton.com/products/830-e) and [7313-S00 receptacle](https://leviton.com/products/7313-s00) document the TT-30 interface rated at 125 V and 30 A. The simulated load assumes nominal 120 V and unity power factor. |
| Hamilton Beach 41065 | 1,500 W | 228.6 × 210.82 × 180.34 | [The kettle](https://hamiltonbeach.com/1-liter-electric-kettle-gray-and-stainless-41065) has a 1 L capacity and a 1,500 W heating element. The [jug lifts off the base](https://hamiltonbeach.com/media/pdphero/41065-hero.jpg). The simulated load remains active until turned off. |
| StarTech.com PAC101146 | 0 W | 45 × 45 × 88, estimated | [The datasheet](https://media.startech.com/cms/pdfs/pac101146_datasheet.pdf) specifies a black 6 ft, 14 AWG cord with a 5-15P plug and 5-15R receptacle. The [molded end](https://www.startech.com/en-us/products/pac101146) and a short bend occupy the displayed envelope. Only the downstream appliance contributes demand. |

## Limits

All meshes are procedural approximations. Cord exits are arranged for access in the editor. Manufacturer photos, manuals and diagrams remain on external sites. The catalog records and 3D shapes work offline.

A successful drag only confirms a route in the simulation. It does not establish the suitability of an extension cord, outlet, protective device or circuit for real equipment. Check manufacturer instructions and applicable electrical requirements before using actual equipment.
