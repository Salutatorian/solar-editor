# Solar Editor mounting compatibility

See the [covering guide](COVERINGS.md) for the 44 choices, examples and references. The editor screens placements by surface, finish and selected angles. A passing combination means the simulation can display it. The linked manufacturer examples illustrate how real products differ. Check the exact product, roof assembly, structure and site loads separately before using a design for construction.

**Reading the table.** “Roof” covers Flat, Gable, Shed, Hip, Pyramid Butterfly and custom Outline. “Flat” means a Flat roof or an Outline at 0°. A Shed set to 0° still counts as a Shed. Ground, Balcony and Carport are separate styles. Roof pitch describes the surface. Rack tilt is measured from that surface.

| Mounts menu | Accepted by the editor | Product evidence and limits of the model |
|---|---|---|
| Cross rail · L-foot | Concrete or timber roof, or Carport | [IronRidge Slotted L-Foot](https://www.ironridge.com/component/ironridge-slotted-l-foot/) connects to a rail. The component page leaves the choice of substrate anchor and carport adapter open. |
| T-mount · post | Timber deck | [Elios T-Foot](https://solarelios.com/t-foot-bracket/) is a rafter or deck foot. The taller simulated post is generic. |
| Flashed foot | Asphalt shingles at 9.47–45° pitch | [IronRidge FlashFoot2 FAQ](https://base.ironridge.com/pitched-roof-mounting/resources) gives 2:12–12:12 for composition shingles. The lower limit rounds upward to 9.47°. Rafter checks remain outside the model. |
| Tile hook | General clay or concrete tile, flat interlocking, S or W tile | [IronRidge All Tile Hook](https://www.ironridge.com/component/all-tile-hook/) covers flat, S and W tiles. Tile shape, clearance and underlying supports are unchecked. |
| Standing seam clamp | Standing seam, snap-lock, single-fold or double-lock seam | [S-5-U](https://www.s-5.com/products/s-5-u-clamps/) depends on seam shape. For example, horizontal seams require at least 16.5 mm projection. The editor checks the finish only. |
| Mini rail | Ribbed steel ≥0.4 mm or ribbed aluminium ≥0.5 mm, pitch 5–75° | [K2 MiniRail MK2, p. 5](https://catalogue.k2-systems.com/media/f1/79/9a/MiniRail-MK2-assembly-en.pdf#page=5) lists standard conditions including 5–75° pitch, ≥0.4 mm S235 steel and ≥22 mm crest width. The simulated rib is 24 mm wide. Grade and real profile dimensions remain unchecked. |
| Ballasted frame | Flat concrete roof, Ground or a supported membrane at 0–5° | [IronRidge ballasted system guide, p. 14](https://files.ironridge.com/ballastedmounting/IronRidge_BRM_EngineeringDesignGuide.pdf#page=14) gives the membrane examples. [Renusol CS+, p. 1](https://www.renusol.com/files/content/Downloads/Datenbl%C3%A4tter/CS/20240910_CS%2B_EN_System%20Datasheet.pdf#page=1) specifies 15° module tilt. The editor allows other angles and does not size ballast. |
| Triangular tilt frame | Flat concrete or timber roof, or Ground | [Renogy RV brackets](https://www.renogy.com/products/rv-tilt-mount-brackets) have distinct 28-inch and 50-inch versions for Renogy modules up to 220 W and 550 W respectively. The editor skips these pairings. |
| Balcony hook | Balcony | [SIC Solar SUS304 hook](https://www.sic-solar.com/sus304-balcony-solar-mounting-bracket-hook_p216.html) depends on railing fit. The editor does not assess railing shape or capacity. |
| Ground post | Ground | [IronRidge Ground Mount](https://www.ironridge.com/ground-based/) uses rails, pipes and foundations. The model omits soil and foundation design. |
| Trapezoidal rib bracket | Ribbed steel roof | [S-5! ProteaBracket](https://www.s-5.com/products/proteabracket/) accommodates rib tops up to 76 mm wide. The editor does not measure the rib profile. |
| Corrugated saddle | Corrugated tin roof | [S-5! CorruBracket 100T](https://www.s-5.com/products/corrubracket-100t/) corresponds to roughly 68 mm rib spacing. The rendered spacing adapts to the roof width. |
| Bonded pedestal | Flat concrete roof | [Solar Stack FAQ](https://solarstack.com/faqs/) lists concrete among several possible surfaces. The editor skips coating and adhesive compatibility. |
| Flashed stanchion | Asphalt shingles at 9.47–45° pitch | [ProSolar FastJack, p. 4](https://www.prosolar.com/s/RoofTrac-UL2703-Installation-Manual-V-42.pdf#page=4) shows a flashed rafter connection. The pitch window is an editor assumption for flashed shingle attachments. |
| SUNGOLD POWER · ground tilt | Ground only, 20°, 25°, 30°, 35° or 40° | [SUNGOLDPOWER two-panel frame](https://sungoldpower.com/products/heavy-duty-adjustable-ground-mount-brackets-for-2-400w-590w-solar-panels) lists 20–40°. The editor uses 5° steps and skips checks on the module pair and size. |
| Hinged triangle · tilt legs | Flat concrete or timber roof, or Ground, 5–60° | [Renogy RV brackets](https://www.renogy.com/products/rv-tilt-mount-brackets) describe roughly 5° adjustments over 0–90°. The editor uses its own range and ignores the physical hole pattern. |
| Telescoping swivel feet | Flat concrete or timber roof, or Ground, 0–45° | [SIC Solar adjustable legs](https://www.sic-solar.com/adjustable-legs-solar-tilt-roof-mount_p264.html) list model-specific ranges of 10–15°, 15–30° and 30–60°, plus custom options. No single listed variant establishes the editor’s full range. |

## What happens when you edit

- **Mounts** shows matches first. Unavailable items are disabled and crossed out. **Where it fits** checks the selected configuration against each actual roof and against example coverings at the same pitch. **Compare all** explains every attachment result. The editor checks the active surface before enabling placement or saving a default. New placements and **Fill** also check the target face. A bare panel can rest on an empty rack without attaching to it.
- **Tilt and lift** are design controls. Except for the three adjustable frames at the end of the table, tilt accepts −85° to +85°. The mount editor accepts 0.09–10 m of lift. Real adjustment travel depends on the assembly.
- **Fasteners** have a separate section view. The R-XPT preset requires a drilled attachment on a concrete roof. Hole depth, bolt reach and slab thickness warnings are advisory.
- **Older projects** can retain combinations outside these rules. Check **Roof → Mounting** for review messages and replace incompatible supports before fitting panels.
