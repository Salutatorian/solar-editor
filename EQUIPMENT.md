# Equipment board

The top right of the board shows solar watts, AC output and battery charge. Use **Run** or **Pause** from any tool. **Power simulation** reopens [the full controls](POWER.md) in the same window. Use **Apply** when you want to return to the main project.

Open **Examples → EG4 practice.solar**, then choose **Equipment**. The board follows a roof edge. You can also open **Equipment** on a new project and press **EG4 practice** on an empty board. It places seven devices and leaves the local leads for you to add.

Open **Wireway practice.solar** for a second board with some local cables already routed through an open wireway. Both examples are editable layouts with invented dimensions.

## Move and inspect

- Left-drag an enclosure to move it. Hold Shift for a 25 mm grid. Drag the background to pan, right-drag to orbit and scroll or middle-drag vertically to zoom. Select a device and press **F** for a close-up.
- Double-click a device or use **Open cover** and **Close cover**. Hover over the front or side of a breaker to identify its circuit. The practice board includes a two-pole battery breaker and PV disconnect. Hover over a terminal for its name. The side panel identifies connected devices. Attached cables occupy the space of direct plug caps. The inverter service cover and wireway lid can close over a routed lead.
- **Board** changes the size and location. Choose a roof and an edge to follow the building, or choose **Free position** for independent coordinates and bearing. One board is stored per project.
- Search **Inverters**, **Batteries**, **Breakers** or **Combiners & feeds**. **Reference** and **Photo** open external documents or family images. A catalog entry without a documented interface has no sockets unless you select an illustrative layout.

## Load and distribution

The optional **Load** box represents fixed AC demand in the [Power simulator](POWER.md). It draws a simulated 600 W for single phase or 1,200 W for split phase when supplied and turned on. Removing it removes its own leads.

Open **Distribution practice.solar** for the upright distribution box and EG4 LL 48V rack battery. These two devices require 0.9.1 or later. For working controls and a powered, prewired rack in 0.10, use **Power practice**.

The **PV combiner** in **Combiners & feeds** offers four or six input pairs. Click the right latch or double-click the case. The red linked switch controls the combined output. Select **4 strings** or **6 strings** to resize. Move any connection from a disappearing input first. The six-input enclosure follows the supplied 340 × 280 × 140 mm photo. The four-input width and internal positions are estimates. Fuse and surge modules are visual.

![Six-input PV combiner](docs/images/combiner-6.png)

Drag **PLUG** from an appliance or extension to an outlet. An empty outlet cannot create a cord. Drag the seated plug back out to park it. Distribution box supply leads share one opening at the bottom. The editor follows the [EG4 6000XP manual’s color scheme](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-6000XP-Manual.pdf#page=22) with black L1, red L2, white neutral and green protective earth. The blue data link stays separate.

For a handled enclosure, open **Combiners & feeds** and search for **Portable distribution box**. The generic upright model has a meter and four numbered outlets. It uses illustrative dimensions and a simulated input layout based on a photo. Use **Appliances** for the [seven demand models and extension](APPLIANCES.md). The legacy generic plug-in appliance assumes 100 W. The separate Daier model remains available.

## Play with the cables

1. **Combiners & feeds → Solar string** adds a remote pair. Assign a rooftop string or a single module to it. The remote connection is a project reference and has no simulated cable length. A deleted or changed start panel can leave the pair unassigned.
2. **Cables** lets you set the illustrated jacket size by AWG or conductor area. Set a length in metres, select **One foot**, or use **Auto length** to match the route. A fixed value is a maximum reach. Leftover cable is not simulated as a coil.
3. Drag from one exposed terminal to another. A red jacket represents positive and a black jacket represents negative on the board. The rooftop leads retain their short polarity marks. A drop in open space leaves a loose end. Grab a plug to reconnect it or drag the jacket to add a bend. Scroll during the drag to change its distance from the board. Entry collars constrain the jacket at the enclosure.
4. **Wireways** adds horizontal or vertical channels. Enter a custom section and length or use a 2 × 2 or 4 × 4 inch section. Drag an existing cable onto an open trough or select the cable and choose **Route via → Update route**. The cable runs through both open ends in one continuous lane. Leave space for entry and exit. Each cable supports one channel and bends on either side. Select the channel to resize it or close the cover.
5. Right-click a visible cable to remove it. Undo and Redo restore edits. Delete and Backspace remove the selection when you are outside a text field. Escape cancels a drag.

## Saving and limits

**Apply** or closing the edited board returns changes to the main project as one undo step. **Discard** cancels them. Use **Save As** to keep the original file.

The JSON-based `.solar` file uses the earliest format that keeps the board intact. Projects without equipment use version 1 and ordinary equipment projects use version 2. Adding [appliance schedules](DAY-TEST.md) or a [configurable house panel or wall plate](HOUSE-PANEL.md) uses version 3, which requires Solar Editor 0.11.0 or later. This prevents an older editor from silently dropping a schedule on save. The [power trace](TRACE-POWER.md), day comparisons and shade-map pins stay in the current window.

Version 4 requires Solar Editor 0.12.0 or newer. The editor uses it for custom inverter policies, saved recovery or grid charge cycles, imported energy and new LifePower4 or WallMount data links or parallel jumpers. Earlier readers reject these files to protect the new state. Use **Save As** to keep an original file for an older app.

This is a visual sandbox. It checks basic matching, occupied ports, some terminal roles, simulated cable length, channel space and case clearances. **Power simulation** estimates off-grid operation and optional [grid charging](POWER.md#grid-charging) on supported models. It omits breaker trip curves, ampacity, regulatory fill, insulation classes, exact bending limits and full wire-to-wire contact. No rating or installation decision follows from a successful connection.

The service bay follows the [EG4 6000XP manual](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-6000XP-Manual.pdf#page=16). Details such as terminal offsets, bore sizes and routing assignments are illustrative. The generic trough is inspired by the [nVent HOFFMAN flat-cover wireway](https://www.nvent.com/sites/default/files/acquiadam/assets/Spec-00136.pdf#page=3). See [inverters](INVERTERS.md) and [batteries, breakers and distribution](STORAGE.md) for the data sources and coverage.
