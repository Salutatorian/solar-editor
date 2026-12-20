# Data and dimensional references

## Panel catalog

- [California Energy Commission equipment lists](https://www.energy.ca.gov/programs-and-topics/programs/solar-equipment-lists) and the [pinned SAM CEC module library](https://github.com/NatLabRockies/SAM/blob/cba319ded1c32a7f5b3ac76545a29e1f7181d238/deploy/libraries/CEC%20Modules.csv). The included table retains a subset of the source fields with a flag for estimated dimensions.
- The manufacturer tables in [China.tsv](Catalog/China.tsv) and [US.tsv](Catalog/US.tsv) cover 252 Chinese-brand variants and 254 North American product variants. Select **Manufacturer sheets** in the catalog to open the linked source. The 33 preliminary Chinese entries are marked in the technology field. JA Solar data came from indexed extracts of official PDFs. The manufacturer blocked direct download during collection.
- The **SunWatts brands** filter groups manufacturer aliases for 22 brands across all catalog sources. [SunWatts brand directory](https://sunwatts.com/solar-panel-brands/)
- [SunWatts.tsv](Catalog/SunWatts.tsv) adds 61 variants across 11 brands from 14 linked datasheets. Each row records the printed model, STC power and voltage at maximum power, frame dimensions and the source PDF.

## Rear junction boxes

[Rear.tsv](Catalog/Rear.tsv) covers the 567 manufacturer rows. Each source URL identifies the corresponding sheet. Box positions are visual estimates on the upright rear drawing, in fractions of panel size. A single box uses the horizontal coordinate from the left in the inset column. Multiple boxes use mirrored inset. Unknown values are marked with a question mark. A zero means a fixed bulkhead. No box position or polarity was taken from a brand name alone.

- [JinkoSolar global installation manual, printed page 24](https://www.jinkosolar.com/uploads/6ae42f8b/JinkoSolar%20Global%20Installation%20Manual_A1.9.pdf#page=29) distinguishes split-box counts. The [QL6 BDX sheet](https://www.jinkosolar.com/uploads/JKM650-680N-66QL6-BDX-AIDC-EN.pdf#page=2) provides the model-specific lengths.
- [First Solar Series 6](https://www.firstsolar.com/-/media/First-Solar/Technical-Documents/Series-6-Datasheets/Series-6-Datasheet.pdf#page=2) and [Series 7 TR1](https://www.firstsolar.com/-/media/First-Solar/Technical-Documents/Series-7/Series-7-TR1-Datasheet.pdf#page=2) include a fixed negative connection.
- [REC Alpha Pure-RX](https://sunwatts.com/content/manual/REC_Alpha_Pure_RX_EN.pdf#page=2) shows four positions along the long edge. The portrait model rotates the printed landscape drawing clockwise. The positive connector is lower in this view.
- [Qcells Q.TRON BLK M-G2+](https://sunwatts.com/content/specs/Qcells_Data_sheet_Q.TRON_BLK_M-G2.pdf#page=2) specifies minimum lengths. [AXITEC 96BB](https://sunwatts.com/content/specs/Axitec_DB_96zlg_worldblackbiperfect_GXXL.pdf#page=2) has a length discrepancy between its table and illustration. Both AXITEC 96BB entries leave length unknown.

## PV cable and contact models

- The generic couplers use the socket and plug profiles in the [Stäubli Original MC4 dimensional drawings](https://portal.staubli.com/content/dam/ecs/catalogs-brochures/RE/SOL-MC4-11014112-en.pdf#page=3). The model includes a recessed pin, insulated socket, two latch arms, windows, seal, ribbed glands and a shared mating plane. The model adjusts proportions around a 50 mm cable-to-collar distance and simplifies small features on large sites.
- The sample polarity assignment follows the example in [Stäubli MA293](https://www.staubli.com/content/dam/ecs/technical-documentation/assembly-instructions/RE/PV_MA293-en.pdf#page=8) and the illustrated cable ends in [Panasonic HIT, Figure 2](https://sunwatts.com/content/manual/330n_install.pdf#page=5). Terminology can depend on the housing or the contact. The UI identifies the contact. The panel data audit covers junction box layout and lead evidence separately from the generic connector models.

## Rails and panel clamps

The preview uses generic profiles and motion. The 12–40 mm mid-clamp gap is a placement rule in Solar Editor. The preview uses a 22 mm example. For product-specific limits and torque, consult the manual for the exact assembly.

- Rail and sliding nut examples. [IronRidge XR rails](https://www.ironridge.com/component/xr-rails/) and [K2 MK2 slot nut with clip](https://catalogue.k2-systems.com/mk2-slot-nut-with-clip-aluminum/2000034)
- K2 SolidRail Solarfastener Assembly EN V9, June 2025. [OneEnd end clamp, page 12](https://catalogue.k2-systems.com/media/24/55/50/SolidRail-Solarfastener-assembly-en.pdf#page=12) and [OneMid mid clamp, page 13](https://catalogue.k2-systems.com/media/24/55/50/SolidRail-Solarfastener-assembly-en.pdf#page=13)

## Roof attachments and supports

- [Solar Electric Supply mount catalog](https://www.solarelectricsupply.com/solar-panel-mounts) and [roof systems](https://www.solarelectricsupply.com/solar-panel-mounts/roof-mounts) for the rail, flashed foot, tile hook, metal bracket, bonded and ballasted families.
- Brackets and flashed attachments. [IronRidge slotted L-foot](https://www.ironridge.com/component/ironridge-slotted-l-foot/), [Solar Elios T-foot](https://solarelios.com/t-foot-bracket/), [IronRidge FlashFoot2](https://www.ironridge.com/component/flashfoot2/), [IronRidge tile hook](https://www.ironridge.com/component/all-tile-hook/) and [ProSolar FastJack](https://www.prosolar.com/fastjack)
- Metal roofs. [S-5-U standing seam clamp](https://www.s-5.com/products/s-5-u-clamps/), [K2 MiniRail MK2](https://catalogue.k2-systems.com/mounting-systems/pitched-roof-systems/k2-minirail-mk2-system/) and [MiniRail assembly guide](https://catalogue.k2-systems.com/media/f1/79/9a/MiniRail-MK2-assembly-en.pdf)
- Frames and supports. [Renusol CS+ ballast](https://www.renusol.com/en/solar-panel-mounting/flat-roof/cs/), [Renogy tilt frame](https://www.renogy.com/products/rv-tilt-mount-brackets), [SIC Solar balcony hook](https://www.sic-solar.com/sus304-balcony-solar-mounting-bracket-hook_p216.html) and [IronRidge ground mount](https://www.ironridge.com/ground-based/)
- Additional rail and flat-roof systems. [Pegasus rails](https://www.solarelectricsupply.com/solar-panel-mounts/roof-mounts/pegasus) and [K2 Dome](https://k2-systems.com/en/product-solutions/dome-6-system/)
- [S-5! PVKIT](https://www.s-5.com/products/pvkit-3-0/), [ProteaBracket](https://www.s-5.com/products/proteabracket/), [bracket drawing](https://www.s-5.com/wp-content/uploads/2016/11/Prod-Lit-ProteaBracket.pdf), [CorruBracket 100T profile](https://www.s-5.com/products/corrubracket-100t/) and [bracket length](https://www.solarelectricsupply.com/solar-panel-mounts/roof-mounts/s-5/s-5-corrubracket-100t). The corrugated sheet uses an approximately 68 mm pitch fitted evenly across its width.
- [Solar Stack guide](https://solarstack.com/wp-content/uploads/2022/08/Installation-Guide.pdf) and [dimensions, page 2](https://solarstack.com/wp-content/uploads/2025/09/Solar-Stack-2025-NOA-24-1216.01.pdf#page=2). The pedestal approximates the standard 8-inch model with a 127 × 203.2 mm footprint.
- [Rawlplug specification guide, page 123](https://rawlplug.com/media/catalog/reference_object/1/5/3/0/15304a9130204135b83107ad15b6cdd4327e576e/Rawlplug_Specification_Design_Guide.pdf#page=123) and [R-XPT M8 table, page 3](https://rawlplug.com/media/catalog/reference_object/f/e/c/7/fec74546f0fd713565d11431b24d56975b116657/R_XPT_Throughbolt_card.pdf#page=3). The section compares 75, 80, 85, 95, 115 and 140 mm lengths, the associated fixture allowances, a nominal 55 mm reference depth, 65 mm minimum bore and 100 mm minimum substrate thickness.
- [Infinity Rack cantilevers](https://www.solarelectricsupply.com/solar-panel-mounts/carport-mounts/infinity-rack/cantilever-structures) for the open-frame concept.

## Solar model

- [NOAA solar position approximation](https://www.gml.noaa.gov/grad/solcalc/solareqns.PDF) and [PVWatts DC model](https://pvlib-python.readthedocs.io/en/stable/reference/generated/pvlib.pvsystem.pvwatts_dc.html).
- [Open-Meteo forecast API](https://open-meteo.com/en/docs) for model-based instantaneous radiation and temperature, and [Open-Meteo geocoding](https://open-meteo.com/en/docs/geocoding-api) using [GeoNames](https://www.geonames.org/). Data attribution under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The app uses these inputs to calculate panel output. The public endpoint is subject to [Open-Meteo's terms](https://open-meteo.com/en/terms).

## Adjustable frames and legs

- [SUNGOLDPOWER 1×2 ground mount](https://sungoldpower.com/products/heavy-duty-adjustable-ground-mount-brackets-for-2-400w-590w-solar-panels) and [mounting manual, printed pages 1–4](https://cdn.shopify.com/s/files/1/0323/4090/2025/files/1x2_solar_mounting_system_20251023.pdf#page=2). The real two-module rack has 515 mm front columns, 1,060 mm rear columns and 1,200 mm inclined beams. Its five settings range from 20° to 40° in 5° steps. The simulation represents the change in front column height and foot position as the frame tilts.
- [Renogy RV tilt brackets](https://www.renogy.com/products/rv-tilt-mount-brackets) illustrate the hinged triangle. The model shows a base, a pivoting upper member and a rear brace that supports the chosen tilt.
- [SIC Solar SIC-FAL2](https://www.sic-solar.com/adjustable-legs-solar-tilt-roof-mount_p264.html) shows the short front support and adjustable rear leg. [KB Star Energy tilt feet](https://kbstar.com.au/product/adjustable-solar-panel-tilt-feet-front-rear-legs) illustrate the telescoping members and bolted pivots. The model simplifies the swivel joints.

The previews scale to the simulated rack. They do not verify product fit, bolt positions or load ratings. The Photo control loads each supplier’s reference image online.
