# Battery racks and DC breakers

The wiring board is a design sandbox. The drawings show mechanical connections. They do not calculate trip curves, fault current, ampacity, restraint or load capacity.

## Open battery rack

The [EG4 three-slot cabinet guide](https://eg4electronics.com/wp-content/uploads/2024/06/EG4-3-Slot-Welded-Cabinet-Quick-Start-Guide.pdf#page=12) identifies a pair of support rails per battery. EG4 also offers an [enclosed six-slot cabinet](https://eg4electronics.com/categories/battery-racking/eg4-enclosed-battery-rack-pre-assembled-6-slot-capacity/). The editor uses open sides, horizontal rails and folded mounting posts to expose the battery ears, handles and cables.

The editor frame is a custom study model sized around the [EG4 LL V2 drawing](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-LL-48V-V2-Spec-Sheet-1.pdf#page=3). Its footprint is 560 × 490 mm. Each bay adds 175 mm of height to a 60 mm frame allowance. The uppermost bay sits half the distance between the first and last bay centers above the rack center. The frame has no bus bars, caster or anchor load model. Its dimensions differ from the commercially enclosed cabinets. Four- and five-bay layouts are simulation options.

## Schneider Electric Acti9 C60PV-DC

The [A9N61651 product reference](https://www.se.com/eg/en/product/A9N61651/c60pvdc-2p-16a-800-v-b-curve/) and [Acti9 catalog, page 24](https://download.se.com/files?p_Doc_Ref=Acti9_Catalogue_2017&p_File_Ext=.pdf#page=24) inform the shape. The A9N616 series shares a four-module front, a linked dark lever and two upper bridges. The device has two protected paths and four lower connection points. The bridges and screen labels are illustrative. Check the exact product diagram before interpreting a terminal assignment. The transparent or removable guards shown in the editor represent inspection access.

## MidNite MNEDC175 and MNEDC250

The [MidNite product page](https://www.midnitesolar.com/productPhoto.php?product_ID=202) and [dimension drawings](https://www.midnitesolar.com/pdfs/MNEDC175-MNEDC250_specs.pdf) show a panel-mounted single-pole breaker with a black molded body, projecting toggle and stud terminals. The models use the 38.10 × 180.98 × 75.38 mm body envelope and a 35° toggle angle. Ampere labels follow the selected catalog entry.

The physical breaker has projecting studs. The simulated service windows expose upper and lower connection points toward the viewer, preserving the established wire positions in saved projects. This simplification does not represent the clearance required behind a physical panel. The single positive path in the wiring board is an example. MidNite describes this family as non-polarized.
