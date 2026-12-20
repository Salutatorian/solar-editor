# Roof coverings and attachment choices

**Roof → Covering → Browse** searches by material or family. Set the measured thickness and pitch before applying a change. **Mounts** shows compatible families first. Hover over crossed-out entries for an explanation or use **Compare all**. A project can contain several roof sections with different coverings.

**Where it fits** checks the configured mount against every roof in your project. The second list compares other coverings using the selected roof shape and pitch with sample thicknesses. For a balcony, carport or ground system, this list uses a flat test roof. Switching covering in the roof editor checks installed hardware at the sample thickness. A selected R-XPT concrete anchor also limits where its mount can go.

## Scope

The 44 choices include a fallback for an unidentified covering. The catalogue groups related profiles from different regions. The [Indian National Institute of Disaster Management housing survey](https://www.nidm.gov.in/pdf/pubs/DRR-housing.pdf#page=36) and [IRC roof assembly categories](https://codes-conv.iccsafe.org/content/IRC2021V3.0/chapter-9-roof-assemblies) illustrate the variety of materials. A country or building shape alone cannot identify a fixing system.

The same drawing pattern can stand in for several materials. Layer thickness values are editable illustration defaults. The editor checks a limited set of rules. It does not model all underlayers, fasteners, clips, wind effects or structural loads. “No modeled attachment” means the library has no matching assembly. Bare panels on these surfaces are for layout practice. Inspect actual conditions with the product supplier and qualified local professionals.

| Family | Covering | Sample mm | Editor options | What to check |
|---|---|---:|---|---|
| Decks | Concrete slab | 150 | L-foot. Flat concrete also has bonded, ballast and tilt options. | A bare slab is assumed. Select the actual covering if the slab has a membrane. |
| Decks | Timber deck | 25 | L-foot or T-post. Flat timber also has tilt options. | Exposed deck only. Check the support below the foot. |
| Low slope | Built-up roofing | 10 | Ballasted frame, 0–5° | Check the surface and pads. Loose gravel is outside this model. |
| Low slope | EPDM rubber | 1.5 | Ballasted frame, 0–5° | Check pad chemistry, ballast loads and wind design. |
| Low slope | Green roof | 120 | No modeled attachment | Vegetation, drainage and support layers need a dedicated mounting system. |
| Low slope | Liquid-applied coating | 2 | No modeled attachment | Coating compatibility and underlying deck are unknown. |
| Low slope | Loose gravel roof | 40 | No modeled attachment | The editor cannot assess the loose surface or support layers. |
| Low slope | Modified bitumen | 4 | Ballasted frame, 0–5° | Check the surface, protection layer and ballast loads. |
| Low slope | PVC membrane | 1.5 | Ballasted frame, 0–5° | Check compatible separation pads, ballast loads and wind design. |
| Low slope | Spray foam roof | 50 | No modeled attachment | The foam and supporting deck need a dedicated detail. |
| Low slope | TPO membrane | 1.5 | Ballasted frame, 0–5° | Check membrane protection, ballast loads and wind design. |
| Metal | Bulb seam | 0.7 | No modeled attachment | A rounded bulb needs a dedicated clamp profile. |
| Metal | Concealed-fix steel | 0.5 | No modeled attachment | The concealed clip profile needs a matching rail adapter. |
| Metal | Corrugated tin | 0.5 | Corrugated saddle | Round waves need a matching saddle. Check wave spacing and sheet material. |
| Metal | Double-lock seam | 0.7 | Standing seam clamp | Check the folded seam dimensions and clamp orientation. |
| Metal | Insulated metal panel | 80 | No modeled attachment | Outer skin and core are separate. Panel-specific fasteners are required. |
| Metal | Metal tile sheet | 0.5 | No modeled attachment | Pressed metal needs a profile-specific attachment. |
| Metal | Ribbed aluminium | 0.7 | Mini rail ≥0.5 mm, 5–75° | Trapezoidal profile. Check alloy, crest width, pitch and spacing. |
| Metal | Ribbed steel | 0.5 | Rib bracket or mini rail, subject to sheet and pitch checks | Trapezoidal sheet. Check rib dimensions, grade and sheet thickness. |
| Metal | Single-fold seam | 0.7 | Standing seam clamp | Check the horizontal fold and compatible clamp profile. |
| Metal | Snap-lock seam | 0.6 | Standing seam clamp | Match the clamp to the snap-lock fold and roof metal. |
| Metal | Standing seam | 0.7 | Standing seam clamp | Check the seam shape against the clamp profile. A plain L-foot has no seam adapter. |
| Metal | Stone-coated steel | 0.5 | No modeled attachment | The editor has no mount for this steel tile profile. |
| Other | Other or unknown | 10 | No modeled attachment | Identify the covering and structure before selecting a mount. |
| Sheets | Corrugated fibre cement | 6 | No modeled attachment | A metal saddle cannot stand in for a fibre cement fixing. |
| Sheets | Glazed roof | 12 | No modeled attachment | The glazing support system is unknown. |
| Sheets | Polycarbonate sheet | 2 | No modeled attachment | No attachment to the supporting frame is modeled. |
| Shingles | Asphalt shingle | 5 | Flashed foot or flashed stanchion, 9.47–45° | Check the flashing, roof pitch and supporting structure. |
| Shingles | Integrated solar tile | 12 | No modeled attachment | Integrated modules need a dedicated roof system. |
| Shingles | Wood shake | 20 | No modeled attachment | The flashed foot is modeled for asphalt shingles only. |
| Shingles | Wood shingle | 10 | No modeled attachment | Wood shingles need a separate flashing detail. |
| Tiles | Barrel tile | 20 | No modeled attachment | Separate pan and cover tiles need a specific flashing and hook. |
| Tiles | Clay or concrete tile | 15 | Tile hook | Check the tile profile and the structure beneath the tile. |
| Tiles | Fibre cement slate | 6 | No modeled attachment | Verify sheet composition and supports. No slate fixing is modeled. |
| Tiles | Flat interlocking tile | 16 | Tile hook | Verify hook clearance and support for this flat tile profile. |
| Tiles | Natural slate | 7 | No modeled attachment | A slate flashing and fixing assembly is missing. |
| Tiles | Plain double-lap tile | 12 | No modeled attachment | A double-lap assembly needs a compatible plain-tile hook. |
| Tiles | S-profile tile | 18 | Tile hook | Check the S-profile hook and clearance under the overlap. |
| Tiles | Stone slab | 50 | No modeled attachment | Stone support and joint details are unknown. |
| Tiles | W-profile tile | 18 | Tile hook | Check the W-profile hook and clearance under the overlap. |
| Traditional | Bamboo roof | 50 | No modeled attachment | The cane or bamboo structure needs a custom support. |
| Traditional | Earth or mud roof | 150 | No modeled attachment | The roof build-up and bearing structure are unknown. |
| Traditional | Palm-leaf roof | 100 | No modeled attachment | The support beneath the leaves is unknown. |
| Traditional | Reed or grass thatch | 250 | No modeled attachment | No support through thatch is modeled. |

## Product references and limits

- **Seams.** [S-5-U](https://www.s-5.com/products/s-5-u-clamps/) and [S-5-S](https://www.s-5.com/products/s-5-s-clamps/) illustrate how folded and snap-lock shapes affect jaw choice. The editor groups these under a generic clamp. [Bulb seams](https://www.s-5.com/products/s-5-z-clamps/) and [Australian KLIP-LOK profiles](https://www.s-5.com/products/s-5-kl7/) use distinct interfaces absent here. The modeled [L-foot](https://www.ironridge.com/component/ironridge-slotted-l-foot/) contains no seam adapter.
- **Metal sheets.** The [K2 MiniRail MK2 guide, p. 5](https://catalogue.k2-systems.com/media/f1/79/9a/MiniRail-MK2-assembly-en.pdf#page=5) identifies the standard sheet thickness and pitch limits used here. Actual grade, crest width, screw seat and spacing need verification. [Corrugated saddles for different pitches](https://www.s-5.com/products/corrubracket-500t-apac/) and [specific insulated-panel approvals](https://k2-systems.com/en/product-solutions/k2-basicrail-system-on-sandwich-panels/) illustrate why the visual pattern alone is insufficient.
- **Roof tiles and slates.** The [IronRidge All Tile Hook](https://www.ironridge.com/component/all-tile-hook/) illustrates flat, S and W tile applications. [Japanese support tiles](https://www.yanegiken.co.jp/products/products-344/), [plain-tile hooks](https://catalogue.k2-systems.com/en/singlehook-flattile/2004416), [slate hardware](https://catalogue.k2-systems.com/roof-hook-singlehook-slate/2005241) and [stone-coated steel bridges](https://quickbolt.com/product/17538) can need different assemblies.
- **Shingles.** The [FlashFoot2 guide, p. 2](https://files.ironridge.com/pitched-roof-mounting/resources/brochures/IronRidge_FlashFoot2_Installation_Manual.pdf#page=2) gives the water-seal range of its example fitting. The stanchion uses the same screening window as a simulator assumption. [Shake-specific flashings](https://files.ironridge.com/quickmount/QMPV-datasheet-QMLC-ClassicShake-web.pdf#page=2) need their own geometry.
- **Low slope.** The [IronRidge ballasted system guide, p. 14](https://files.ironridge.com/ballastedmounting/IronRidge_BRM_EngineeringDesignGuide.pdf#page=14) provides the modeled covering list and slope range. Pad compatibility, roof capacity, sliding and wind loads remain outside the simulation. [Welded TPO supports](https://dome-solar.com/en/solar-mounting-system/roof-solar-tpo/), [EPDM systems](https://dome-solar.com/en/solar-mounting-system/roof-solar-epdm/) and [vegetated roof systems](https://www.bauder.co.uk/products/baudersolar-g-light) illustrate other arrangements.
- **Concrete.** [Singapore EMA](https://www.ema.gov.sg/consumer-information/solar/preparing-for-solar) describes alternative methods. [ICC-ES ESR-5606](https://icc-es.org/wp-content/uploads/report-directory/ESR-5606.pdf#page=2) explains the limits of the example bonded pedestal evaluation. A matching base in the simulator cannot establish a bond to the supporting structure.
- **Fragile or unusual construction.** [HSE fragile surfaces](https://www.hse.gov.uk/construction/safetytopics/fragile.htm), [Australian asbestos guidance](https://www.asbestossafety.gov.au/about-asbestos/understanding-asbestos/dangers-asbestos-cement-roofs) and [Historic England guidance](https://historicengland.org.uk/advice/technical-advice/building-services-engineering/installing-photovoltaics/pv-arrays-on-buildings) describe risks outside the editor's scope. Seek specialist assessment where construction is uncertain.

See also the [17 attachment families](MOUNT-FIT.md) and [regional presets](ROOF-REFERENCES.md).
