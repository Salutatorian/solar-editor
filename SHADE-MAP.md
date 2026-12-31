# Daily shade map

Open **Stats → Shade map** on Windows, macOS or Linux. The map shows how much DC energy each panel loses when roofs or other panels block direct sunlight. It includes unconnected panels and skips empty racks. No equipment board is required.

## Try the shaded example

![Morning shade from the east roof reduces the output of the nearest panels](docs/images/shade-map.png)

1. Choose **Shaded example**. Sixteen 430 W panels sit on the lower wing of an L-shaped roof in Nairobi. A taller roof to the east blocks morning sun.
2. Check the full 24 hours. On 21 March 2026 the array loses about **3.04 kWh (6.8%)** to shade. It produces 41.70 kWh of estimated panel DC against 44.74 kWh with no obstruction.
3. Choose panel **#6** or **#12**. Each loses about 446 Wh (15.9%). Choose **Show peak hour** to see when the loss in watts was greatest for that panel. The two eastern panels lose more than the panels along the west edge.
4. Choose **All panels** and **Full 24 hours**. Click **Pin result**, then **Lower east roof**. Reducing the eastern roof from 8.5 m to 3 m removes the simulated shade in this example. The comparison shows about 3.04 kWh less loss.
5. Choose **My project** to return to your layout. The example has its own pin. It never replaces the project.

## Find a panel and compare a move

- North is up. Roof edges, cutouts and panel faces follow the project geometry. The scale bar is in metres. A vertical panel appears as a narrow line.
- Select a panel in the map, the panel list or the list of largest losses. **Locate** zooms to the selection. Select empty space or **All panels** to return to array totals. Use the wheel or **+** and **−** to zoom, drag to pan and choose **Fit** to see the site.
- Colour represents the percentage lost. Hover for the exact panel ID and energy values. Labels show more detail as you zoom. Grey means there is no light for a percentage comparison or the model bypasses shade.
- The chart shows one bar per elapsed hour. Teal is available panel DC and orange is lost DC energy. Together they show the unobstructed estimate. Click a bar or choose its hour above the plan. Click the selected bar again or choose **Full 24 hours** to return to the day.
- Choose **Pin result** and keep the map open. Move a panel in the main editor and choose **Refresh** in the map. The pin compares the same hour or full day for the array or the same panel ID. Check that you kept the panel count, sun settings and project consistent. **Clear pin** removes the comparison.
- **Cancel** stops a calculation and keeps the last completed map. Results and pins stay in the window. Running the map does not save a project, change the sun, advance equipment time or add an undo step.

## Which day is shown?

**Clear sky** uses the place and local date set in **Sun**. From Stats the calculation starts at the first valid local time of that date, normally midnight. Opening **Shade map** from the **24-hour test** uses that test’s start time. The map covers 24 elapsed hours. The local clock can skip or repeat an hour at a daylight-saving transition, so the finish time may differ from the start time on the clock.

**Custom sun** and **current weather** hold a single set of conditions for 24 hours, with no sunrise, sunset or peak hour. A weather snapshot cannot forecast the rest of the day. **Unlimited sunlight** keeps panels at rated power and bypasses shade. Use **Use clear sky** to try a moving sun at the saved location without editing the project. **Use project sun** restores the fixed calculation.

## Reading the estimates

For a moving sun, the calculation samples the midpoint of each five-minute interval. It traces 12 rays from the front of each panel. Roof surfaces and other panels can block direct light. The open carport frame, cables, mounts, walls, vegetation and other unmodelled objects do not cast shadows in this calculation.

At each sample the map compares two panel DC outputs. Both use the same sun angle, panel tilt, diffuse light, ground reflection, ambient temperature and module characteristics. One uses the visible fraction of direct light and the other admits the full beam. The model recalculates cell temperature at each irradiance. Five-minute power readings in watts are integrated into watt-hours.

**Loss percentage** is the energy lost divided by unobstructed energy. Array percentages use summed energies so a small panel and a large panel count in proportion to their output. A dash means the reference energy is zero. **24-hour peak loss** is the largest sampled difference in watts and the first time it occurred. Brief shadows between samples may be missed.

These are geometric estimates at panel level. They exclude series mismatch, bypass-diode switching, cable losses, inverter clipping, charge limits, trial panel additions and the equipment simulator’s moving cloud variation. The map cannot predict delivered AC energy or the result of a physical installation.
