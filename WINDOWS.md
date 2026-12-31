# Solar Editor for Windows

Solar Editor is a native 3D solar layout simulator for Windows x64. Run **SolarEditor.exe** on a PC with OpenGL 3.3. The standalone build includes the runtime. The smaller download requires .NET 10 Desktop Runtime x64.

To try the wiring controls immediately, open **Examples → Wiring practice.solar** and select **Wiring**. Four loose panels are on a shed roof. Press **Find plugs** for a close-up. Use **Fit all** to see the whole array again. The first two already share a cable. Drag the second panel’s free + onto the third panel’s −. Right-click any connected curve to disconnect it and press Ctrl+Z to restore it. **File → New** starts with a bare roof.

## Layout

The toolbar follows the build order **Roof → Mounts → Panels → Wiring → Equipment**. To start from hardware, choose **Mounts → Place rack**, click a surface, and press Esc. Then select the rack in **Panels** and choose **Fit panel to rack**.

Open **Examples → Separate roofs.solar** to explore three faces meeting along a split ridge and a separate wing. This example uses the Sydney solar clock and 19 bare panels.

Open **Examples → Courtyard.solar** for an editable U-shaped outline and loose panels with the solar clock set to Saipan. This is a practice layout with invented dimensions. Try **Roof → Edit outline** or switch to **Sun** and drag the time slider.

- Start with the bare roof. Change its shape, material, thickness and pitch in **Roof**, then press **Apply**. Use **Add roof** for another surface. Select a face in the viewport or in the list.
- **Roof → Roof examples** opens the [regional gallery](ROOF-REFERENCES.md). Search by place, shape or material. Rotate the preview and choose **Use roof**. Customizing a template leaves the project location and sunlight unchanged. A gallery or hand-drawn roof replaces the untouched starter roof. In an existing project it adds a new roof beside the current ones.
- **Roof → Draw roof** opens a grid in metres. Click each corner, then click the first corner to close the outline. Or choose Rectangle, L shape or U shape. Drag any corner, click a closed edge to insert another point, or type coordinates and choose **Move corner**. Shift aligns to the preceding point. Ctrl suspends grid snapping. Middle-drag pans, the wheel zooms and Ctrl+Z undoes a change.
- **Single plane** slopes down the drawing at the chosen pitch. Select **Ridge across** or **Ridge down** on a new or empty outline and set the ridge position as a percentage. Pitch applies to the longest run. The shorter slopes meet it at a common height. Each resulting section is independent after creation. Keep each section at least 0.5 m wide and deep with pitches up to 80°. A single outline can include recesses. For a closed courtyard, draw separate wings around the opening.
- **Roof → Site plan** places separate buildings or roof sections on one grid. Drag freely or hold **Shift** to constrain motion and **Ctrl** to snap to an edge, corner or the 0.25 m grid. **Draw section** shows the existing roof footprints. Duplicate copies a section without its panels. You can edit position, bearing, low-edge height and pitch separately. **Apply site** checks the project and commits all changes in one undo step. Verify the resulting joins and clearances visually. Sections can overlap. The editor does not infer valleys or automatically rejoin faces you move apart.
- For optional tracing, choose **Draw roof → Underlay → Load image**. Choose a local overhead image or measured drawing, then **Set scale**. Click two points and enter their known distance in metres before tracing. The underlay uses plan distances. A photograph taken at an angle can distort measurements. Calibrating moves the image scale only. The image stays in memory for subsequent new outlines in this project. Neither pixels nor the file path are stored in the project.
- **Edit outline** reshapes a section around its center. Width and depth scale the plan. The selected face reports actual sloped length, which can exceed the plan depth. Roof geometry stays independent of the chosen solar location.
- For a parking canopy, choose **Carport** and apply. Choose the column layout and stall spacing. **Individual beams** controls each extra member's direction, offsets, length and section.
- **Panels → Catalog** filters by manufacturer, technology, source or model. **Listed dimensions only** hides size estimates. **Save as custom model** stores a reusable local entry. **Place panel** repeats on clicks until Esc. **Fill face** fits up to 500 per action. Repeat to continue.
- Choose **SunWatts brands** in the catalog to search 22 brands across all sources. The filter groups alternate manufacturer names. Select a model with a source link and click **Datasheet** to open its PDF.
- New panels start bare. Check **Include mount with new panels** to place panels and racks together.
- **Wiring** exposes the back of the array. Choose an extension first if needed, then hold the left mouse button on a loose + or − plug and drag it to the opposite plug on another module. Release to connect. The moving lead stops at its own available reach. The other lead can meet it within its own reach. The boxes stay fixed.
- A short red band behind the positive plug distinguishes the two black leads. Drop a loose lead within its reach to park it. On a connected run, drag either coupling or the cable jacket, then scroll during the drag to raise or lower it. The editor saves these positions. **Reset slack** clears manual bends. Right-clicking a wire parks the free plugs near their couplings with a small separation. An extension belongs to a connection and is removed on disconnect.
- Drag the connector model in the sidebar to rotate it, scroll to zoom and double-click to return to the original angle. **Show joined** changes the example only. **Inspect** beside a connection moves the camera to the actual joint in the project. **Polarity marks** hides or restores the + and − labels.
- While dragging, press **G** over a surface to add a guide, **Backspace** or **Delete** to remove the last guide and **Esc** or right-click to cancel. A click alone leaves the plugs loose. **Right-click a connected wire** to disconnect just that cable. **Ctrl+Z** restores it. Right-drag still orbits. The sidebar also has a **Remove** button for each connection.
- **Stats** shows connected and unconnected panel counts. Each string lists open terminals, panel count, summed rated Vmp, rated watts, available panel DC and cable lengths. Expand **Panels in series order** to inspect individual modules. Available DC sums panel estimates before mismatch and conversion losses.
- **Sun** offers custom light, clear-sky location and time, a weather snapshot or unlimited sun. Place search and weather use the internet. You can enter coordinates offline and save snapshots with the project. **Look at sun** aims the camera at the sun when it is above the horizon. **Back to roof** restores the previous view.

- **Sun → Set local time · clear sky** enables a date picker and minute slider. Drag to preview shadows, then release to commit once. Try **09:00**, **13:00**, **15:00**, **16:00**, **17:00** or **18:00**. Type **1547** or **15:47** and press Enter for a specific time. Output updates on release. City searches use the supplied time zone. Coordinates use the offset you enter. A weather snapshot keeps its own timestamp and offset.

## Equipment

Choose **File → Examples → Overnight practice**, then **Power simulation → Run 24 hours** to [compare battery and panel upgrades](DAY-TEST.md). **House panel practice** has a [configurable breaker panel](HOUSE-PANEL.md) and separate wall outlets. Choose **Trace power** on an appliance to see [what supplies it](TRACE-POWER.md). For panel losses open **Stats → Shade map** in the main editor.

Open **EG4 practice.solar** and choose **Equipment**. Double-click a case to expose or cover the terminals. The [equipment guide](EQUIPMENT.md) covers local cables, wireways and project compatibility.

## Mounts and clamps

Hover over a placement marker to identify the offered end clamp, mid clamp or fastener.

- Set **Panels → Frame (mm)** to the panel's frame depth. If the catalog entry lacks this measurement the editor uses a 44 mm illustrative frame. Changing the frame adjusts the top lip, clamp and bolt while retaining the rear wire positions. A project with one panel model opens with that model selected for new panels.
- In **Examples → Clamp contact.solar**, a mid clamp rests across two matching 35 mm example frames. **Mounts → Seat clamp** lowers the bolt head and locks the contact. Both loose and seated jaws touch the frame. A single rigid mid clamp needs level rims on both sides. For unequal rim heights, use compatible independent supports. **Fit all** shows the entire project.

- Open **Examples → Rail practice.solar**. In **Panels**, choose **Place panel**, point just to the right of the Jinko panel and hold **Shift** while clicking. The preview aligns to the frame edge. The status bar shows the gap. Leave **Include mount** off for independent panels. With no modifier the cursor controls placement. Ctrl explicitly centers on an empty rack.
- **Shift** also aligns a dragged panel beside a neighbor. The starting gap is 22 mm in the simulation. An existing mid clamp sets the joint center. A stock break can shift the spacing to keep both fasteners on a channel. Placed end clamps keep their own clearance. A frame can cross a rack boundary. Two panels cannot occupy the same space.
- In **Mounts**, select the rack and open **Rail length / cut…**. Choose **One piece** or **Custom length** and tick **Span aligned racks** to run both rails across aligned supports of the same attachment type on this face. With no rack selected, changes set up new racks. For covered rails use **Hide panels**. Fixed bolt, tray and pedestal positions have no extrusion control.
- Enter metres or feet. **Length** sets the full run. **Stock length** sets repeated sections, with zero for a single piece. Use **Trim left** or **Trim right** to shorten that end. **Apply** changes both parallel rails together. Ctrl+Z restores the previous rails. The simulation checks roof bounds, modeled feet and occupied clamp slots. It does not rate spans, design splices or verify loads. Moving an individual support moves its portion of the run. Reapply **Span aligned racks** after rearranging the row.

- Open **Examples → Adjustable frames.solar** for the adjustable ground frame, hinged triangle and telescoping feet. In **Mounts**, select a frame and change edge lift or tilt. The preview follows the adjustment. Choose **Apply to selected mount** to update the site. The SUNGOLD POWER style uses the five reference angles. Moving its tilt slider adjusts low-edge height to maintain the rear pivot height when clearance permits. The two numeric fields allow independent edits. Dimensions and mechanism travel scale to the template. A fitted rack owns one module. Independent panels can share extended rails.
- **Roof → Covering → Browse** searches 44 covering choices. Select the covering, check the layer thickness and pitch, and click **Apply**. The editor crosses out changes that conflict with installed hardware at the sample thickness. Remove the incompatible mounts or use another roof. Bare panels alone leave the choice open.
- **Mounts** lists matching families first. Crossed-out entries are unavailable. Hover for the reason or open **Compare all** for a side-by-side list. **Where it fits** checks your chosen hardware against your project and then compares alternative coverings at their default thickness. You can view blocked parts in **3D preview**. Use **Place rack** or **With panel** to apply your choice.
- The [attachment table](MOUNT-FIT.md) documents 17 families. The [covering guide](COVERINGS.md) describes examples and limits. A match means the simulator accepts the surface and attachment family. Actual profile, fastener, wind, waterproofing and structural checks still require product-specific review. Older mismatches open for review under **Roof → Mounting**.

- To start with hardware, choose **Mounts → Place rack** and click a surface. End placement with Esc. Choose **Panels → Place panel** with the mount checkbox clear. A loose panel can rest over a rack and move independently. Hold **Ctrl** to center over the rack, or **Shift** to line up with a neighbor. Neither modifier permanently attaches the panel.
- To attach, select the loose panel and choose **Fit to rack** with the displayed rack number. Alternatively, select an empty rack and choose **Fit panel to rack**. Use **Separate panel and rack** to split them again. **L** toggles position lock. Panel clamps are separate parts.
- **Mounts** shows the selected attachment instantly. Drag its image to rotate, double-click to fit and toggle **Show in place** to see the surrounding hardware. **Source** opens the reference page. When available, **Photo** requests an online example from the manufacturer beside the 3D model. Availability depends on the website and local image codecs.
- To add hardware later, select a bare panel, open **Add mount** and press **Attach mount to panel**. **Remove mount, keep panel** detaches the hardware and its clamps. **Remove panel, keep rack** removes the panel’s cables and frame-bound clamps. Loose hardware placed along the rack stays with it.
- **Mounts → 3D preview** shows the attachment, rail, T-slot fastener and spring clamps. Drag to rotate, wheel to zoom, middle-drag to pan and **Fit** to reset. Toggle **Show in place** for context. Move the slider to inspect the fastener or clamp travel. Open the product link for the selected part or browse the [manufacturer examples](REFERENCES.md#rails-and-panel-clamps).
- Open **Examples → Clamp practice.solar** and choose **Mounts**. **Add mid clamp** places a loose T-clamp. **Add end clamp** places the one-sided version. Click along the exposed rail, even on empty racks. Circles mark suggested positions. Hold **Ctrl** for exact placement. Gaps between separate rail sections stay clear.
- **Move loose clamp** lets you pick a part and click a new position on matching hardware. **Seat clamp** checks contact with one frame for an end clamp or two for a mid clamp. **Add frame bolt** targets the marked holes on bolt or tray supports. Click **Remove clamp** and the fastener to remove it. Finish with **Done** or Esc. See the [hardware guide and references](CLAMPS.md).
- Older projects retain their mounts. Versions 0.3 and later save clamps explicitly. Add any previously automatic clamps manually.

## Controls

Press **Tab** to switch directly between CAD and flight. You can also enter flight with **View → Fly** or **Fly** on the toolbar. In flight, aim with the mouse and click at the crosshair. Release a movement key to stop immediately. **Esc** returns to CAD and frees the cursor.

In **Edit → Settings**, choose **CAD** (default) or **Flight** as the startup mode. With Flight selected, click the viewport to start flying. The same settings control rotation, pan, zoom and mouse-look sensitivity, plus flight speed. **Cast sun shadows** toggles viewport shadows independently of the power calculation.

| Control | Action |
|---|---|
| Right drag / wheel | Orbit / zoom in CAD |
| Left drag on empty space or Shift + right drag | Pan in CAD |
| Middle drag up or down | Zoom at the original pointer position |
| Left click | Select or place |
| Left drag | Move a selected item in CAD or drag a plug in Wiring |
| WASD / mouse | Fly forward, left, backward and right / look around in flight only |
| Space / C / Shift | Ascend / descend / fly faster in flight only |
| Shift while moving / placing | Align adjacent frame edges. Away from other panels, a drag follows one axis. |
| Ctrl while dragging or placing | Center on a rack or use the optional 5 cm grid |
| L / R / F | Lock position / rotate panel / focus |
| Backspace or Delete | Remove the selection, an outline corner or an unused site section. During wire routing, remove the last guide. In Move loose clamp, remove the picked clamp. |
| Ctrl+D / Esc | Duplicate / cancel a pending action in CAD |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+N / Ctrl+O / Ctrl+S / Ctrl+Shift+S | New / open / save / save as with the mouse released |
| View menu | Fit the site, align the view or hide the properties pane |

Projects are JSON files with the `.solar` extension. Settings, recent paths and personal modules are in `%LOCALAPPDATA%\SolarEditor`.

## Model and data

The SAM / CEC table includes legacy modules and repeated model names. For 16,001 entries missing dimensions, the app estimates width and length using listed area and a 1.7 aspect ratio. Those records are flagged. Manufacturer supplements include rated STC front power, maximum-power voltage and frame dimensions with source links. Series can overlap across sources. The US table covers North American product lines, and brand labels identify suppliers. Production country depends on the specific module. Manufacturer sheets use default temperature assumptions of 45 °C nominal cell temperature and −0.34%/°C unless a SAM entry with its own coefficients is selected. Each project stores the selected module and its wiring data. Earlier projects retain their saved lead lengths. Reselect a sourced entry and use **Apply to panel** to adopt its updated rear data.

### Rear layout and reach

Choose **Catalog → Layout + leads + polarity** to restrict results to the 265 entries with evidence for all three fields. The 567 manufacturer rows include 559 usable lead pairs and 507 box layouts. Published minima are modeled conservatively and labeled. Positions are visually estimated from drawings. Some suppliers specify one common cable length. Options, order codes and connector variants can differ. Rotating a panel rotates the existing harness.

The remaining 21,677 SAM / CEC rows lack rear specifications in the imported data. A generic simulation uses three boxes, a center row, positive on the left when seen from behind and 0.6 m per lead where no length is known. **Rear view and junction boxes** shows the upright back, labels estimates and lets you edit the box pattern, polarity, position and each lead independently. A zero length represents a fixed connector. Check the exact panel label before relying on reach.

The scene shows a generic MC4-style pair using the metal contact convention. In this simulation the positive lead has a female socket in a narrow projecting housing with locking tabs. The negative lead has a recessed male pin inside a wider receiving sleeve. Grip either body to drag it. The assembled preview follows the final cable curve and an extension has a coupling at each end. The cable jacket is modeled at a nominal 7 mm diameter. The shapes are illustrative. Actual contact assignment, mating compatibility and specific connector dimensions depend on the supplied parts.

Lengths are measured from modeled box ports. The editor rejects closed strings, occupied or same-sign terminals, short runs and roof intersections. Curves approximate hanging cable and roof contact with a fixed total length. One supporting plane is modeled per span. Use guides near ridges and changes of surface. Contact with other hardware, plug compatibility, bend limits and cable clips are outside the model.

Run `python tools/rear_audit.py` to export the row-by-row CSV. A question mark means missing or conflicting evidence. The underlying [rear table](Catalog/Rear.tsv) joins by exact name and source. In the upright rear view, L and R describe positive on the left or right and B describes the lower positive on the REC edge arrangement.

The [Power simulation view](POWER.md) uses the roof estimate as input to its battery and appliance model.

The roof estimate uses approximate solar angles, a simplified air-mass model or current modeled weather, 12 direct-sun samples per panel, isotropic diffuse sky, ground reflectance 0.2 and a linear cell-temperature correction. Roof and panel occlusion affect estimated DC. The estimate excludes rear-side gain, inverter losses, electrical mismatch, detailed beam shadows and energy integration.

The hardware previews use generic shapes and motion. Seating a clamp shows contact only. The fastener diagram enlarges thin layers for visibility. The R-XPT M8 option compares selected catalog dimensions for standard embedment in uncracked concrete with a modeled 10 mm allowance above the fixture. Fit checks cover dimensions only. Structural loads, wind uplift, anchor capacity, edge distances, waterproofing and electrical safety require separate design checks.

## Build

Use Windows x64 with the .NET 10 SDK. The CEC table and supplemental data ship with the source. Regenerate the base table with `python tools/catalog.py` if needed.

```powershell
dotnet run -c Release
dotnet run --project tests/NavigationChecks.csproj -c Release
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
dotnet publish -c Release -r win-x64 --self-contained false -p:UpdateVariant=light -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## Updates

Each executable includes the built-in projects under **File → Examples**. Equipment examples open directly on the board. Use **Apply**, then **Save** to keep an edited copy. The updater leaves any project files and documents beside your EXE untouched. Open **Updates → Release notes and downloads** for the latest [illustrated changelog](CHANGELOG.md) and the full ZIP with updated offline guides.

The bottom **Updates** control checks stable public GitHub releases. The default repository is Salutatorian/solar-editor. You can turn off automatic checks in the Updates dialog. Only use a repository you trust to distribute executable code. Automatic checks can run at startup. Choose **Download**, then **Install**. The app checks the release asset, file size, SHA-256 digest, product and version before installation. These checks rely on the configured repository and GitHub. The app prompts to save unsaved work before restart. Install from a writable directory.

The source includes [Desktop release automation](.github/workflows/windows-release.yml). In your own public GitHub repository with Actions enabled, push a version tag such as `v0.8.0` on the intended commit. The workflow runs the editor tests, builds both x64 variants with the repository embedded, then publishes the portable executables and archives. An ordinary branch push does not create a release. Each build looks for its matching executable. A local test build can set `-p:UpdateRepository=OWNER/REPO` during publishing.

See [references](REFERENCES.md) for product sources and simulation methods. The original code is under the MIT license. See [third-party notices](NOTICE.txt) for bundled dependencies and data.
