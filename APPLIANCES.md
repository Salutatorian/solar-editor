# Household appliances

The [appliance catalog](Shared/Appliances.cs) adds eleven electrical loads and one extension to the equipment board. A **PLUG** represents a complete mains connector. On the model it is picked at the visible end of the appliance lead. The other end connects to a compatible **OUTLET** in the simulator. The extension has one of each.

To compare starting inputs, pause the clock, switch **Power variation** off and reset the AC remotes. To see the effect of changing a load, connect the Air King fan to a powered distribution box and switch it on. Its simulated demand is 85 W. Switching on the Mac mini as well increases the pair’s demand to 150 W. That pair would use 150 Wh in an uninterrupted simulated hour, before system losses.

## Daily schedules

Open **Power simulation → Schedules** to set one or more runs per appliance, including runs across midnight. Leave its power switch on. An AC that is outside its scheduled hours draws no power and its room drifts toward ambient. Open [Overnight practice](DAY-TEST.md) to compare two thermostat targets while charging an EV.

## Cooling, heating and workshop loads

Open **Appliance practice**. Click a device name in **Power simulation** to inspect it. Drag the plug from an appliance to a compatible outlet. The heater and both cooling units require direct outlets in the simulation. The heater and sander have two blades. The mini-split’s indoor head and outdoor unit move together, with one cord at the outdoor end. The heater and mini-split start with a six-foot cable limit when no custom cut length is set.

The sander draws 60% to 100% as the modeled workload changes. The heater varies by up to 1.5% around the selected setting. Compressor starting surge and tool stall are outside the simulation.

## AC remotes

Select **Mini-split** or **Window AC** under **Power simulation**, or click the unit on the board. The remote shows the target in Fahrenheit and Celsius. **Cooler** and **Warmer** change it by one degree Fahrenheit. Tap **Fan** to cycle speeds. **Fan only** stops the compressor and disables the temperature keys. **Reset remote** restores 72°F cooling and the original fan setting. Use **Apply** and save the project to keep your settings.

### Try a cooling cycle

1. Select **Mini-split**, lower its target to **68°F** and choose **60×**. Press **Run** if paused. This speed moves the entire electrical simulation forward one minute every second.
2. Watch **Room** on the remote. The mini-split tapers its input as the air cools. At 68°F the outdoor fan and compressor stop. The small remaining load comes from the indoor fan.
3. Leave it on to see cooling restart at 69°F, or choose **Turn off**. The meter drops to zero and the air gradually warms toward 80°F. Turning off the supply, tripping a breaker or running out of battery also stops active cooling.
4. Try **Window AC**. Its fixed-speed compressor stays near full input until it reaches the target. It then cycles on and off as the temperature drifts.

![The mini-split near 68 degrees with a 16-watt indoor fan load](docs/images/room-cutoff.png)

### What the thermostat models

Each AC has its own room. A new cooling room starts at 80°F. A room initialized in heating mode starts at 64°F. Switching modes preserves the current air temperature and changes the simulated surroundings. A mini-split in Heat stops at the selected temperature and resumes 1°F below it. Fan only lets the room drift toward the previous ambient temperature. **−1°F room** and **+1°F room** nudge the current temperature. **Reset remote** restores the starting room and controls for that AC.

The room uses an illustrative heat capacity of 220 BTU/°F and heat transfer of 110 BTU per hour per °F. With the compressor off, the temperature difference from ambient falls exponentially with a two-hour time constant. Only delivered compressor power changes the active heat transfer. The [room model](Shared/AirRoom.cs) uses the rated thermal capacities listed below. Airflow, compressor modulation and fan wattages are estimates. Weather, insulation, humidity and heat from other appliances are outside this model.

- **LG window unit** offers Cool, Fan only and three fan speeds. Try the arrows, mode and fan keys on the powered 3D face. The Timer key is visual only. [LG controls](https://gscs-manual.lge.com/DGZ/MFL70960603/en-us/main.html#topic_22)
- **Zone Air mini-split** offers Cool, Heat and Fan only. Speeds cycle through Auto, Quiet, Low, Medium, High and Turbo. [Zone Air manual](https://zone-air.com/manuals/ZoneAirWallMountManual.pdf)

![Window unit with its front controls and remote set to 74 degrees](docs/images/remote-window.png)

The remotes are simplified simulator controls. The LG target ranges from 60–86°F and the Zone Air target from 61–86°F. Temperature steps, fan wattages, modulation and cycling are assumptions. The Zone Air heat profile uses about 723 W as a reference, calculated from 9,400 BTU/h and a COP of 3.81 at 47°F outdoors in the [specification sheet](https://zone-air.com/spec-sheets/zone-air-9k-btu-115v-mini-split-spec-sheet.pdf). The heating profile uses this reference input across the simulated range.

**Power variation** controls small fluctuations. The thermostat runs with either setting. Pause the simulation to hold a reading. Use **Apply** and save to keep each room’s temperature and compressor state. Earlier projects initialize from their saved test temperature or the mode default. Older apps may discard room progress when saving.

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
