# Inverter catalog

Solar Editor includes 43 manufacturer models with power connections and 2,343 additional SAM / CEC rating records. A voltage variant can have its own rating record. Different lists may include the same product. The total is a count of records.

Select **EG4 6000XP** for a first experiment. Compare the housing in **Photo** with the exposed terminals in **Reference**. Some image links open the first page of a manufacturer PDF. The catalog and 3D models work offline. Opening a source or photo requires internet access. The project distributes no manufacturer photos or manuals.

## What the model shows

- Width, height and depth come from the referenced edition. Case details and terminal positions are illustrative. Dimensions may include or exclude a mounting bracket as specified below.
- A pair such as **PV1+** and **PV1−** belongs to one PV input. A and B suffixes distinguish two string inputs on the same maximum power point tracker (MPPT). Input labels in the simulation can differ from printed abbreviations.
- **BAT** identifies the battery circuit. **GRID** and **AC IN** identify a grid or input interface. A hybrid grid interface may transfer power in both directions. **LOAD** or **AC OUT** identifies a load or output interface. **GEN** identifies a generator interface. The letters identify roles only.
- The model groups duplicate battery lugs by polarity and represents each neutral or protective earth bus by one point. It keeps neutral and protective earth distinct. Some cable assemblies appear as individual conductor roles. Data ports, auxiliary contacts, sensors, bonding hardware, internal jumpers and switching circuits are outside this catalog.
- A visual fit or a permitted drag does not establish electrical compatibility. The editor does not validate system voltages, phase, current, approved batteries, protection or grounding. Refer to the exact equipment revision and qualified installers for real installations.

## EG4 equipment

Dimensions are in millimeters, in width × height × depth order. Page references count the first PDF page as 1.

| Model | Cabinet | How the power connections differ | Manufacturer evidence |
| --- | --- | --- | --- |
| 6000XP | 457 × 648 × 132 | Two MPPTs, one pair each. Battery lugs to the left of load, grid and generator, with PV inputs to the right. Neutral and earth bars below. Off-grid model. | [Manual](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-6000XP-Manual.pdf#page=12), pp. 4–5, 12, 19–20 and 23 |
| 18kPV-12LV | 520 × 870 × 285 | Three trackers with 2, 1 and 1 string pairs. PV block to the left. Rated AC output depends on grid voltage. | [Manual](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-18KPV-12LV-Manual.pdf#page=17), pp. 3–5 and 17 |
| 12000XP | 530 × 870 × 150 | Two trackers with two pairs each. The smart load interface is separate from the main load. Battery-only output is 12 kW. PV-assisted ratings vary by revision. | [Manual](https://eg4electronics.com/wp-content/uploads/2024/09/EG4-12000XP-Manual.pdf#page=19), pp. 4–5, 19 and 43 |
| 12kPV | 520 × 750 × 285 | Two trackers with two pairs each. Nominal AC power is 8 kW. The diagram shows physical ports, including ports unused in the illustrated configuration. | [Quick start](https://eg4electronics.com/wp-content/uploads/2024/05/EG4%C2%AE-12kPV-Quick-Start-Guide.pdf#page=3), pp. 3–4 and 18, [cable box](https://eg4electronics.com/wp-content/uploads/2024/09/EG4-12kPV-Wiring-Diagrams.pdf#page=3) |
| FlexBOSS21 | 566 × 773 × 285 | Three trackers with 2, 2 and 1 pairs. Grid and load connections only on the AC side. The separate GridBOSS enclosure is outside this model. | [Manual](https://eg4electronics.com/wp-content/uploads/2024/08/FlexBOSS-21-Manual.pdf#page=24), pp. 7–9 and 24 |

## Other manufacturer models

| Manufacturer | Included variants | Evidence and limits |
| --- | --- | --- |
| Sol-Ark | 12K-2P-N | [Manual](https://www.sol-ark.com/wp-content/uploads/prod-doc/SK140-0003-002-12K-2P-N-EN-Manual-1-1.pdf#page=7), pp. 7, 9 and 16. The split-phase illustration uses two pairs per tracker and a 9 kW continuous AC rating. |
| Solis | S6-EH1P 3, 3.6, 4.6, 5 and 6 kW L-EU | [Bottom view](https://www.solisinverters.com/uploads/file/Solis_Manual_S6-EH1P%283-6%29K-L-EU_EUR_V1,3%2820250630%29.pdf#page=3) and [data sheet](https://www.solisinverters.com/uploads/file/Solis_datasheet_S6-EH1P%283-6%29K-L-EU_Global_V3,4_202411.pdf#page=2). Grid and backup interfaces shown separately. [Product image](https://www.solisinverters.com/global/energy_storage_inverters8/3_6k_s6_l_gl.html). |
| GoodWe | ES G2 3000, 3600, 3600M, 5000, 5000M, 6000 and 6000M | [Data sheet](https://en.goodwe.com/Ftp/EN/Downloads/Datasheet/GW_ES%20G2_Datasheet-EN.pdf#page=2) and [system guide](https://us.goodwe.com/Ftp/EN/Downloads/User%20Manual/GW_Residential-Smart-Inverter-Solutions_Quick-Guide-ES-G2-LXA-LXU-EN.pdf#page=4). The 3000 model has a single tracker. M variants have different battery ratings. [Product image](https://emea.goodwe.com/es-g2). |
| Deye | SUN-3.6K and 5K SG03LP1-EU | [German manual](https://de.deyeinverter.com/deyeinverter/2024/05/07/instructions_sun-3.6-5k-sg03lp1-eu_240507_de-1.pdf#page=4), pp. 4, 14–15 and 45–46. If direct PDF access is blocked, see the [manufacturer product page](https://de.deyeinverter.com/product/hybrid-inverter-1/sun36-5ksg01-03lp1eu.html). Case excludes connectors and mounting parts. Regional power limits apply. |
| Huawei | SUN2000 L1, 2 through 6 kW, seven variants | [Australian manual, issue 06](https://solar.huawei.com/-/media/Solar/attachment/pdf/au/service/residential/SUN2000-2-6KTL-L1-UserManual.pdf#page=19), pp. 18–19, 42, 102 and 104. The selected 2022 edition lists 365 × 365 × 156 mm including bracket. A [later European sheet](https://solar.huawei.com/-/media/Solar/attachment/pdf/eu/datasheet/SUN2000-2_3_3_68_4_4_6_5_6KTL-L1.pdf#page=2) lists 365 × 375 × 156 mm. The family photo comes from that sheet. |
| Hoymiles | HMS-600, 700, 800, 900 and 1000-2T | [European manual](https://www.hoymiles.com/uploadfile/1/202506/53b96847a7.pdf#page=9), pp. 9, 15 and 24. Two PV pairs and one AC trunk connector. [Family photo](https://www.hoymiles.com/uploadfile/1/202506/3e58c1d079.pdf). |
| Enphase | IQ8-60-M-US and IQ8PLUS-72-M-US | [Data sheet](https://enphase.com/download/iq8-and-iq8-microinverters-mc4-connectors-data-sheet#page=2), pp. 2–3, and [North American manual](https://enphase.com/download/iq8-series-microinverter-installation-and-operation-manual#page=13), pp. 13 and 34–37. Double-insulated case with one PV pair and two AC line roles. Dimensions exclude mounting bracket. |
| Victron Energy | MultiPlus-II 230 V, nine 3–15 kVA variants | [Dimensions](https://www.victronenergy.com/media/pg/MultiPlus-II_230V/en/technical-specifications-mp-ii-230v.html), [interfaces](https://www.victronenergy.com/media/pg/MultiPlus-II_230V/en/installation.html) and [family photo](https://www.victronenergy.com/inverters-chargers/multiplus-ii). Inverter/chargers with two AC output roles and no PV inputs. Ratings use VA. |

## Offline SAM / CEC inventory

The [pinned SAM inverter table](https://github.com/NatLabRockies/SAM/blob/cba319ded1c32a7f5b3ac76545a29e1f7181d238/deploy/libraries/CEC%20Inverters.csv) uses the same revision as the PV module library. Its 2,343 ratings cover 152 manufacturer labels. The project retains the source name, AC rating, AC voltage, DC reference voltage, MPPT bounds and CEC hybrid flag. The original BSD 3-Clause notice is in [NOTICE.txt](NOTICE.txt).

The source provides no enclosure dimensions or terminal layouts. Those entries start with no ports. Choosing a simulated interface adds generic terminals. The hybrid field alone never adds a battery port. The display uses three illustrative boxes based on AC power. They provide visual scale only.

| SAM AC output | Generic box in mm |
| --- | --- |
| Under 1 kW | 260 × 190 × 55 |
| 1 kW to under 100 kW | 500 × 650 × 220 |
| 100 kW and above | 1200 × 1900 × 750 |

Run `python tools/inverter_catalog.py` from a checkout to rebuild the embedded table. Pass the original CSV path as the first argument to run offline. The importer checks the pinned source digest and row count. Each SAM ID derives from the full source name including its voltage suffix. Keep existing IDs and terminal labels stable for saved projects.
