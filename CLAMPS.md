# Module fasteners

Open **Examples → Clamp practice.solar** and select **Mounts**. A loose Jinko panel rests on the left rack. The right rack is empty. Both use short rails over standing-seam anchors. Start with **Add end clamp** and click a circle beside the panel. Click **Seat clamp**, then click the part. Try **Add mid clamp** on any exposed part of the empty rail. It stays loose until there are two suitable frame edges.

## How the editor works

- Choose **Panels → Frame (mm)** for the modeled frame depth. The legacy 44 mm default is an assumption when no depth is provided. Both loose and tightened jaws rest on the actual raised lip when a compatible frame is present. Tightening lowers the bolt and locks the contact. The two rims of a shared clamp must be level. The 35 mm frames in **Clamp contact** are an editable example.

- For a continuous channel, select a rail in **Mounts → Rail length / cut…**. **Span aligned racks** joins the matching supports on the same face. Set **Stock length** to zero for a single piece. A positive stock size leaves visible cuts. The simulation blocks a clamp if its modeled nut would cross a cut or hang off a rail.
- Hold **Shift** near another panel when placing or dragging. The editor starts with a 22 mm gap, follows a staged T-clamp when present and checks nearby positions around stock cuts. Frame edges can sit on either side of a support boundary. The T-clamp marker uses the actual midpoint of two supported frames. An end marker belongs on an exposed outer edge. All fasteners are placed by hand.

- Click an exposed channel for a loose part. Dashed lines indicate rail segments. Markers suggest positions. Hold **Ctrl** to ignore the suggested positions on a rail. Fixed bolts and pedestal clips use marked points.
- **Move loose clamp** takes two clicks. Select a loose part, then click the destination on a matching interface. Esc cancels. Use **Remove clamp** to free a seated part. Ctrl+Z restores a removal.
- **Seat clamp** checks frame contact. A loose panel can rest on an empty rack and make contact without being centered. Fitting it later centers it, which can require moving a clamp first. The editor rejects moves that would leave a seated fastener without contact.
- The selected tool chooses a role. The rack under the pointer determines the specific hardware family. The visible attachment dropdown configures new placements. Changing a rack to a different interface requires removing incompatible parts first.
- **Add frame bolt** is available on bolt and tray models. Placement uses the modeled fixing points. The editor does not have factory rear-hole data for each module.
- Cross rails, flashed feet, tile hooks and ground posts use XR-style hardware. T-foot, stanchion, seam, mini rail, trapezoidal bracket, saddle, balcony hook, ground tilt frame and telescoping legs each use their own simulated rail family. Bonded bases use pedestal clips. The two independent triangle presets use frame bolts. The ballast preset uses tray fasteners.
- The example placement rules model a limited set of assemblies. Product dimensions, real frame-height ranges, splice exclusions, actual clamping zones, hole patterns, torque and structural capacity still need separate verification. Check any entered frame depth against the module drawing. A loose part is a planning aid. Use each manufacturer's installation sequence for the actual product.

## Module clamps on metal roofs

Choose the module clamp from the hardware immediately below the frame. The same roof bracket may carry a rail or a dedicated direct mount. A mid clamp bridges two adjacent frames where they share a support. An end clamp grips one perimeter frame.

### Rail channels

- **Cross rail and L-foot.** The [K2 slotted L-foot](https://k2-systems.com/en-us/product-solutions/l-foot/) connects to the rail’s side channel by T-bolt. The module clamp engages the top channel separately. The [CrossRail manual, pp. 13–20](https://k2-systems.com/wp-content/uploads/2024/03/CrossRail-AI-EN.pdf#page=13) shows a Cross Clamp serving both mid and end positions, with approximately 17 mm between frames and 38 mm minimum rail extension at the end.
- **Standing seam with rails.** The [S-5-U or U Mini](https://www.s-5.com/products/s-5-u-clamps/) grips a compatible seam. Its threaded attachment point takes the rail connection via suitable hardware. [IronRidge XR, PDF pp. 6–7](https://files.ironridge.com/pitched-roof-mounting/resources/brochures/IronRidge_Flush_Mount_Installation_Manual.pdf#page=6) lists both anchors and shows rail-mounted [UFO mid clamps](https://www.ironridge.com/component/ufo/) for 30–46 mm frames and [EFO ends](https://www.ironridge.com/component/efo-universal-end-clamp/) for 30–40 mm. Check each clamp’s range separately.
- **Short rail on trapezoidal sheet.** [K2 MiniRail MK2, pp. 5–11](https://catalogue.k2-systems.com/media/f1/79/9a/MiniRail-MK2-assembly-en.pdf#page=5) accepts K2 Clamp MC/EC 25–40 mm or OneMid/OneEnd 30–42 mm. A clamp needs a real segment under it. The portrait diagram places the clamp bolt between the roof screw axes. Short-side clamping needs module manufacturer approval.

### Through-slots and direct mounts

- **Trapezoidal ribs.** The [ProteaBracket](https://www.s-5.com/products/proteabracket/) has a reversible L-foot. The upright orientation supports a side-bolted rail. The horizontal orientation accepts a bottom-bolted rail or PVKIT. [TrapBracket 2.0](https://install.s-5.com/install/td-bracket-install-instructions) uses a top through-slot and a separate M8 nut.
- **Rounded corrugations.** The [CorruBracket 100T](https://www.s-5.com/products/corrubracket-100t/) has a slotted top for an M8 bolt and nut with either a rail connection or compatible direct hardware. The taller [100T PV](https://www.s-5.com/products/corrubracket-100t-pv/) supports direct PVKIT. A bolt slot alone cannot capture a rail-channel nut.
- **Direct mount on seam clamps or compatible brackets.** [S-5! PVKIT 2.0](https://www.s-5.com/products/solar-panels-on-metal-roof-pvkit-2-0/) uses a disk and standoff with MidGrab between frames or EdgeGrab at the perimeter, for 30–46 mm frames. Place each assembly over an actual attachment within the module’s clamp zone. Its [manual, pp. 10–12](https://www.s-5.com/wp-content/uploads/2019/03/S5%23U00ae-PVKIT%23U21222.0-Solar-Manual.pdf#page=10) gives a 25.4 mm MidGrab gap along the module column. Spacing across columns is independent.

## Simulation limits

The editor uses a 12–40 mm gap for aligned frame guides. Real systems have specific spacing and eligible frame heights. A mid clamp needs a shared support. A separate option uses factory rear flange holes, as shown in [Canadian Solar’s module manual, sections 6.1 and 6.2](https://www.canadiansolar.com/wp-content/uploads/sites/3/2026/01/CS_Installation-Manual_PV-Modules_EN-v3.1-EN.pdf#page=14). The editor leaves clamp zones, adapters and actual profiles unverified. Simulated fit cannot establish load capacity or bonding.

## Pitched-roof rails and module clamps

Roof attachments support rails. Module clamps engage the rail and grip the panel frame. In Solar Editor, placing a loose clamp on an empty rack reserves a position. Seating an end clamp requires contact with one frame. Seating a mid clamp requires contact with both frames on a shared support.

| Editor attachment | Manufacturer example | What the example establishes |
|---|---|---|
| Tile hook | [IronRidge All Tile Hook, XR manual p. 14](https://files.ironridge.com/pitched-roof-mounting/resources/brochures/IronRidge_Flush_Mount_Installation_Manual.pdf#page=15) | The slotted hook carries the rail. The [XR module hardware, p. 6](https://files.ironridge.com/pitched-roof-mounting/resources/brochures/IronRidge_Flush_Mount_Installation_Manual.pdf#page=7) includes UFO mid fasteners and UFO end fasteners with stopper sleeves. |
| Flashed foot | [IronRidge FlashFoot2, XR manual p. 11](https://files.ironridge.com/pitched-roof-mounting/resources/brochures/IronRidge_Flush_Mount_Installation_Manual.pdf#page=12) | The flashing assembly supports an XR rail on composition shingles. The [assembly drawing, sheet 3](https://files.ironridge.com/pitched-roof-mounting/resources/florida-approval/IronRidge_Florida_Product_Approval_XR_FlashFoot2_Installation_Instructions.pdf#page=3) shows the rail connection and separate end and mid clamps. |
| Flashed stanchion | [ProSolar FastJack and RoofTrac, pp. 8–10](https://www.prosolar.com/s/RoofTrac-UL2703-Installation-Manual-V-42.pdf#page=8) | The stanchion supports RoofTrac rail. ProSolar [limits its clamps to RoofTrac](https://www.prosolar.com/s/RoofTrac-UL2703-Installation-Manual-V-42.pdf#page=9) and [shows end clamps positioned before the first module](https://www.prosolar.com/s/RoofTrac-UL2703-Installation-Manual-V-42.pdf#page=10). |
| Timber T-foot | [Elios T-foot](https://solarelios.com/t-foot-bracket/) and [two-panel rail kit](https://solarelios.com/black-2-panel-solar-rail-mounting-kit/) | The kit pairs T-feet with rails and module clamps. The [Elios universal clamp](https://solarelios.com/elios-universal-end-and-middle-clamp-black-adjustable/) specifies VH52B rails and 30, 35 or 40 mm frames. The editor uses a generic support shape. |

**Simulation limits.** Assembly order varies. [IronRidge, p. 6](https://files.ironridge.com/pitched-roof-mounting/resources/brochures/IronRidge_Flush_Mount_Installation_Manual.pdf#page=7) shows the first module in place before the mid fastener and its neighbor. Staging all loose clamps first is a planning option. The editor uses a geometric tolerance for gaps from 12 to 40 mm. Matching geometry alone cannot establish product compatibility.

A shared panel gap assumes a continuous rail. A rail splice joins separate rail lengths. [K2 SolidRail, p. 5](https://catalogue.k2-systems.com/media/24/55/50/SolidRail-Solarfastener-assembly-en.pdf#page=5) requires clamps to be at least 20 mm from a splice. Its [OneEnd](https://catalogue.k2-systems.com/media/24/55/50/SolidRail-Solarfastener-assembly-en.pdf#page=12) and [OneMid](https://catalogue.k2-systems.com/media/24/55/50/SolidRail-Solarfastener-assembly-en.pdf#page=13) diagrams illustrate the preview mechanism. Confirm the exact rail, clamp, frame and module clamping zones in the applicable manuals.

## How modules attach to the example frames

The module joint is separate from the bolts that set tilt, join rails or secure feet. Use a mid clamp only where two compatible frames actually share the same rail or pedestal. A single module with top clamps takes end clamps at exposed edges. Separate stands stay independent even when close together.

| Example | Module joint |
| --- | --- |
| Adjustable frame (Tripod) | Match the selected frame. A Renogy-style independent bracket uses rear bolts as below. The [SIC-FAT1 triangle, step 5](https://www.sic-solar.com/adjustable-triangle-solar-panel-roof-mounts_p135.html) carries separate rails and clamps, so a shared-rail variant can use mid and end clamps. |
| HingedTriangle | **Frame bolts.** The [Renogy RV kit](https://www.renogy.com/products/rv-tilt-mount-brackets) lists four M6 hex bolts separately from the pivot knobs. The related [MTS-TM100 manual, pp. 6–7](https://www.renogy.com/content/files/Manuals/MTS-TM100.pdf#page=6) illustrates bolting brackets through the rear frame mounting holes. These are distinct models. |
| SunGoldFrame | **Rail end and mid clamps.** [SUNGOLDPOWER 1×2, step 5](https://cdn.shopify.com/s/files/1/0323/4090/2025/files/1x2_solar_mounting_system_20251023.pdf#page=7) illustrates both on the two cross rails. Show the mid clamps at the shared panel seam. The illustrated end clamps fit 30 or 35 mm frames. |
| SocketLegs | **Rail end and mid clamps.** [SIC-FAL2, steps 4–5](https://www.sic-solar.com/adjustable-legs-solar-tilt-roof-mount_p264.html) places the rails on the legs. The adjustable pivots remain below the rails. |
| Ballast | **Rear frame bolts** on each independent Renusol CS+ tray. [Assembly diagrams, pp. 9–11](https://www.renusol.com/files/content/Downloads/Installationsanleitungen/20241010_CS%2B_AllLanguages_InstallationGuide_v1.pdf#page=9) show a bolt through the frame flange and optional rear grip clamps, which grasp one frame from underneath. Neither joint bridges panels. Other ballast systems differ, e.g. [K2 D-Dome Railless²](https://k2-systems.com/en-us/product-solutions/dome-mid-clamp/) uses actual mid clamps. |
| BondedBase | **End and mid clamps directly in the Solar Stack pedestal channels.** The adhesive is below the pedestal. A continuous rail is optional. [Clamp illustrations, p. 22](https://solarstack.com/wp-content/uploads/2021/06/SOLAR-STACK-Installation-Manual-v2.1-rev-2021.pdf#page=22) · [Contractor guide, p. 3](https://solarstack.com/wp-content/uploads/2022/08/Contractors.pdf#page=3) |
| GroundPost | **Rail end and mid clamps.** [IronRidge Ground Mount, p. 8](https://files.ironridge.com/groundmounting/brochures/IronRidge_Ground_Mount_Installation_Manual.pdf#page=8) uses UFO fasteners between panels. The outside edge takes an EFO or a UFO with a stopper sleeve. |
| BalconyHook | **Rail end and mid clamps** on [SIC Solar’s SUS304 system, steps 5–6](https://www.sic-solar.com/sus304-balcony-solar-mounting-bracket-hook_p216.html). The hook carries support rails on the balcony railing. It does not grip the module itself. |

These examples guide visual choices. Frame-hole locations, clamp zones and allowable loads depend on the specific module and supporting system.
