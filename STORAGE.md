# Batteries, breakers and portable power

The [storage catalog](Shared/StorageCatalog.cs) contains 30 battery configurations, 99 breaker variants plus [seven DIHOOL variants](Shared/Dihool.cs) and one portable distribution box. Each rating or stack size has its own entry. The models work offline. **Reference** and **Photo** open external manufacturer material when available. Some photos show a product family or appear on a manual cover. For Blue Sea, **Reference** opens the dimension drawing and **Photo** opens the model page with electrical ratings. Regional sites may redirect or require browser verification. The project includes no manufacturer images or manuals.

To see the difference between two battery layouts, search for **LifePower4** and then **US5000**. Both have two terminals of each polarity. The EG4 terminals sit on opposite ends of the front panel. Pylontech groups both banks on the right. Labels such as **BAT+** and **BAT2+** let you select individual terminals on the same bank.

In the [power simulation](POWER.md#battery-profiles), the EG4 LL, LifePower4 48 V V2 and WallMount 48 V profiles have logical **BMS IN** and **BMS OUT** ports. Matching packs can share the simulated parallel studs. Each active pack needs a reporting link for percentage-based grid charging. The blue links show the data path only. Connector placement, protocol compatibility, pack addressing and actual wiring are outside this model.

## Two-pole breaker

The [DIHOOL DHM1B-2P table](https://www.dihool.net/detail_DHM1B-2P-Electric-Linear-Actuator/2504_457) lists the same frame dimensions for the seven variants from 160 A through 400 A. The practice board uses the photographed 250 A label. The handle opens both simulated poles together. Press the red test button to trip, then click the handle to reset to off. A second click turns it on. Geometry, terminal positions and assumed input direction are for simulation. The ampere label does not define an automatic protection curve.

![Two-pole battery breaker](docs/images/dihool.png)

## Battery references

Dimensions use width × height × depth in millimeters. **Estimated** marks a known conflict or a simplified configuration. Connector positions, enclosures and fittings are illustrative throughout.

| Family | Entries | What the model represents |
| --- | ---: | --- |
| EG4 LL 48V | 1 | Uses the [V2 envelope](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-LL-48V-V2-Spec-Sheet-1.pdf#page=3) and the [LL family terminal diagram](https://eg4electronics.com/wp-content/uploads/2024/05/EG4-LL-48V-24V-Manual.pdf#page=3). The yellow logo, display, and hardware layout follow a supplied reference photo. The exact revision and terminal offsets are estimates. |
| EG4 LifePower4 V2 | 3 | The [48 V](https://eg4electronics.com/wp-content/uploads/2024/06/EG4-LifePower4-Spec-Sheet.pdf), [48 V Auto ID](https://eg4electronics.com/wp-content/uploads/2025/12/EG4-LifePower4-48V-V2-Auto-ID-BMS-Protocol-SR-48-100-LP4-IN-03-Spec-Sheet.pdf) and [24 V](https://eg4electronics.com/wp-content/uploads/2024/06/EG4-LifePower4-24V-Battery-Spec-Sheet.pdf) drawings give a 483 × 154 × 470 envelope including rack ears. The tables give a 442 mm chassis width and 155 mm height. See the [front terminals](https://eg4electronics.com/wp-content/uploads/2024/06/EG4-LifePower4-Connections-Paralleling-Guide.pdf#page=9). |
| EG4 WallMount | 4 | [100 Ah Indoor](https://eg4electronics.com/wp-content/uploads/2024/12/100Ah-Indoor-WallMount-User-Manual.pdf#page=5) uses the manual’s 193 mm depth. The [product page](https://eg4electronics.com/categories/batteries/eg4-wallmount-indoor-100ah-lithium-battery/) lists a different depth. [280 Ah All Weather](https://eg4electronics.com/categories/batteries/eg4-wallmount-all-weather-battery/) uses the listed 880 mm height. The [WPOWER manual](https://eg4electronics.com/wp-content/uploads/2025/09/EG4-WallMount-All-Weather-Battery-User-Manual.pdf#page=4) shows 916 mm. The 314 Ah [outdoor](https://eg4electronics.com/wp-content/uploads/2025/04/EG4-Outdoor-314Ah-WallMount-Battery-User-Manual.pdf#page=17) and [indoor](https://eg4electronics.com/wp-content/uploads/2025/10/EG4-WallMount-314Ah-Indoor-Battery-Quick-Start-Guide.pdf#page=16) models include a stud in each five-point bank. |
| Pylontech | 2 | [US5000](https://en.pylontech.com.cn/profile/upload/2024/09/25/RESS-Installation%20Manual-US5000%20US5000-B%205PMPA08-00219_V1.0_20240925124144A058.pdf#page=11) and [US3000C](https://en.pylontech.com.cn/profile/upload/2024/09/25/RESS-Installation%20Manual-US3000C%205PMPA08-00222_V1.0_20240925124107A057.pdf#page=9) include rack ears in the width. Depth excludes handles. |
| Deye | 2 | [RW-F16 EU](https://deyeess.com/wp-content/uploads/2026/02/Deye-ESS-User-Manual-RW-F16-EU-DEEN-With-Wheel-V01.pdf) and [RW-G10.6](https://deyeess.com/wp-content/uploads/2025/12/30240301005264_-RW-G10.6-%E4%BD%BF%E7%94%A8%E8%AF%B4%E6%98%8E%E4%B9%A6-DEYE-V02.pdf) show a single logical DC pair and exclude external supports. |
| Victron Energy | 8 | [Lithium NG](https://www.victronenergy.com/upload/documents/Datasheet-Lithium-NG-batteries-12%2C8V-25%2C6V-51%2C2V-EN-.pdf#page=2) models show two threaded M8 inserts. The separate battery management system and communication cables are omitted. |
| BYD | 10 | [Battery-Box Premium V2.2, section 14](https://bydbatterybox.com/uploads/downloads/240819_BYD_Battery-Box_Premium_HVS%26HVM_Operating_Manual_V2.2_EN-66c3074aaaf17.pdf#page=49) covers four HVS and six HVM towers. The [tower illustrations](https://www.bydbatterybox.com/#anchor1) show the selected module count. Dimensions include the controller and base. Each complete tower has one DC pair. |

## Breakers

**IN** and **OUT** distinguish sides in the simulation. A single DC pole shows the positive conductor at both ends. The marks on polarized devices depend on the actual equipment and application.

| Family | Entries | Conductors and case |
| --- | ---: | --- |
| Schneider Electric [Acti9 iC60N](https://download.se.com/files?p_Doc_Ref=Acti9_Catalogue_2017&p_File_Ext=.pdf#page=8) | 60 | Fifteen C-curve ratings for each of one through four protected poles. The two- and four-pole examples assign one pole to N. All poles are protected. |
| Schneider Electric [C60PV-DC](https://download.se.com/files?p_Doc_Ref=Acti9_Catalogue_2017&p_File_Ext=.pdf#page=24) | 11 | Two bidirectional PV paths. All four terminals are below the handle. The height includes the barriers. |
| MidNite Solar [MNEPV](https://www.midnitesolar.com/productPhoto.php?product_ID=183) | 17 | Single-pole polarized PV breakers. The housing uses the [QY DIN drawing](https://www.midnitesolar.com/pdfs/MNEPV_Series_Circuit_Breakers_DataSheet.pdf#page=8) as an estimate. |
| MidNite Solar [MNEDC175 and MNEDC250](https://www.midnitesolar.com/pdfs/MNEDC175-MNEDC250_specs.pdf) | 2 | Panel mount with line and load studs. Body depth excludes projecting studs. |
| Blue Sea Systems [285-Series](https://www.bluesea.com/products/7187/285-Series_Circuit_Breaker_-_Surface_Mount_100A) | 9 | Surface-mount, manual-reset thermal breakers. Models 7181–7189 share the [285 surface housing](https://d2pyqm2yd3fw2i.cloudfront.net/files/resources/dimensioned_drawing/285-Surface.jpg) in the editor. The 48 V DC maximum is below the nominal 51.2 V of several batteries in this catalog. |

## Portable distribution

A second, generic **Portable distribution box** in **Combiners & feeds** models the upright case, carry handle, meter and four covered outlets shown in a user reference photo. Its dimensions and input positions are estimates. It has no verified electrical ratings.

The [Daier POP-4-20A-METER](https://www.daierswitches.com/products/4-outlet-power-distribution-box) has a handle, meter and four covered NEMA 5-20R receptacles. The model uses one plug target per outlet. The 20 A rating is per receptacle. The page gives conflicting depths of 85 mm and 4.53 inches. The simulation uses 85 mm. The meter is visual only.

## Simulation limits

A successful connection only establishes a modeled route. The editor does not establish electrical compatibility, simulate fault interruption or validate protection, current, grounding, clearances or battery communications. Use exact revision documents and qualified professional review for real installations.
