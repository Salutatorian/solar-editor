# Solar Editor changelog

[Downloads](https://github.com/Salutatorian/solar-editor/releases/latest) · [Report a bug](https://github.com/Salutatorian/solar-editor/issues/new/choose) · [All commits](https://github.com/Salutatorian/solar-editor/commits/main)

## 0.12.0 · Battery recovery and grid backup

[Release](https://github.com/Salutatorian/solar-editor/releases/tag/v0.12.0) · [Changes since 0.11.2](https://github.com/Salutatorian/solar-editor/compare/v0.11.2...v0.12.0) · [Simulation checks and references](POWER.md#how-we-checked-it)

- **Fixed** an empty battery staying at zero when the appliances requested more power than the morning sun could provide. PV now charges the bank while AC waits for the restart percentage.
- **Added** per-inverter reserve, restart, grid source, grid start and stop levels and a charging limit in watts. Try an outage in **Grid backup practice**.
- **Added** a grid import curve and daily kWh to **Run 24 hours** when grid support is enabled. **Trace power** shows why a load is waiting and follows a wired grid feed during import.
- **Changed** the tracker estimate so a fully shaded string cannot suppress a sunny string in parallel. A missing weather snapshot follows the local day again.
- **Corrected** pack power limits, uneven battery sharing, charge transfer during thermostat operation and interruptions in short schedules. A branch cannot trip from appliance demand while the inverter is only charging.
- **Extended** logical BMS links and matched-pack jumpers to LifePower4 48 V V2 and WallMount profiles. Older projects keep grid charging off. [New saved state requires 0.12.0](EQUIPMENT.md#saving-and-limits).

<details>
<summary>See a bank recovering under morning sun</summary>

![Appliance practice at 08:00 with solar charging and the AC restart level visible](docs/images/pv-recovery.png)

</details>

<details>
<summary>See grid demand over a full day</summary>

![The overnight comparison shows when two battery configurations draw from the grid](docs/images/grid-import.png)

</details>

## 0.11.2 · Power controls in every Equipment tab

[Release](https://github.com/Salutatorian/solar-editor/releases/tag/v0.11.2) · [Changes since 0.11.1](https://github.com/Salutatorian/solar-editor/compare/v0.11.1...v0.11.2)

- **Added** a direct **Power simulation** button beside **Equipment** in the main editor.
- **Moved** power controls above the scrolling sidebar. Check solar watts, AC output and battery charge while inspecting a device or browsing the catalog. Run, pause or return to the full simulation without using Apply.
- **Removed** duplicate controls in device forms. The AC remote still lets you change the simulation speed.

<details>
<summary>See the new controls above a working AC remote</summary>

![Power simulation, playback and three live readings above the remote](docs/images/power-shortcut.png)

</details>

## 0.11.1 · Yellow sun

[Release](https://github.com/Salutatorian/solar-editor/releases/tag/v0.11.1) · [Changes since 0.11.0](https://github.com/Salutatorian/solar-editor/compare/v0.11.0...v0.11.1)

<img src="docs/images/solar-editor.png" alt="Round yellow sun fading to amber" width="64" height="64">

Look for the yellow sun on the desktop app. Both Windows editions carry the icon inside the executable. The Mac app bundle includes it, and Linux uses it in the running app and supplies a PNG for launcher shortcuts. The workspace, project colors and save format stay the same.

## 0.11.0 · Will it last the night?

[Release](https://github.com/Salutatorian/solar-editor/releases/tag/v0.11.0) · [Changes since 0.10.5](https://github.com/Salutatorian/solar-editor/compare/v0.10.5...v0.11.0)

Open **Overnight practice → Equipment → Power → Run 24 hours**. In the fresh example a battery bank runs dry before sunrise. Compare an extra pack, two more panels, a warmer room or an earlier EV start to find out which ones avoid the outage.

### Added

- [Run 24 hours](DAY-TEST.md) shows two designs under the same sunlight. Drag the chart or jump to sunrise and the first supply gap. Inspect AC demand, delivered power, room temperature, accepted solar and battery energy.
- **What-if comparisons** try extra battery capacity, a longer series string, a different thermostat target or a change in appliance hours. Closing the preview leaves the original design and playback time intact.
- **Schedules** support multiple daily periods, overnight runs, accelerated playback, undo and saved projects.
- [Daily shade map](SHADE-MAP.md) shows panel losses in Wh and percent. Pin a result, move a panel and refresh to compare. Try the shaded example without disturbing your project.
- [House panel practice](HOUSE-PANEL.md) adds a 30-space cabinet with an opening door, removable trim, a circuit directory, switchable breakers and separate wall outlets.
- [Trace power](TRACE-POWER.md) highlights the route from a device and marks the first interruption. The trace follows edits and clock changes.

### Changed

- Daily studies reuse the roof geometry when checking shade. The live meter and studies share the panel calculations.
- An overload on a configurable house circuit trips that branch. Other circuits can stay powered. In the example, switching the kettle on with the heater trips the Break room while the Office keeps running.
- Both new examples ship on every desktop platform. The previous 15 examples still open. Only projects using schedules or the new panel and outlets move to version 3 of the `.solar` format. Use Solar Editor 0.11.0 or later to open those files.

<details>
<summary>Compare the battery bank, room temperatures and schedules</summary>

![A battery bank running dry before sunrise compared with one extra battery](docs/images/day-test.png)

![A mini-split at 68°F and 74°F](docs/images/day-ac.png)

![Schedules for an EV and two rooms](docs/images/schedules.png)

</details>

<details>
<summary>Inspect the new house panel and trace a tripped circuit</summary>

![Circuit directory, main switch, breakers and unoccupied spaces](docs/images/house-panel.png)

![Interior view with simulated bus bars and feed points](docs/images/house-interior.png)

![Tracing an unpowered heater through a wall plate to its tripped branch](docs/images/trace-trip.png)

</details>

<details>
<summary>See the hourly shade map</summary>

![Panel-level shade loss and hourly DC energy on the East wing example](docs/images/shade-map.png)

</details>

The energy balance, branch trips and hardware interiors are simulations. See the linked guides for assumptions and limits.

## 0.10.5 · Live room temperatures

[Release](https://github.com/Salutatorian/solar-editor/releases/tag/v0.10.5) · [Changes since 0.10.4](https://github.com/Salutatorian/solar-editor/compare/v0.10.4...v0.10.5)

In **Appliance practice → Equipment → Power**, click **Mini-split**. Set **68°F**, select **60×** and press **Run** if paused. Watch the room cool, then turn the unit off and watch the temperature climb.

### Added

- Each AC has a room that changes temperature over time. The remote shows the live room temperature, target, power and compressor status. You can pause or speed up the clock directly on the remote.
- Saved projects keep the current temperature and compressor state. Older projects start from their test room setting or the default for that mode.

### Changed

- The mini-split reduces power as it nears the target. The window AC runs at nearly constant input until its compressor switches off. Both use only indoor fan power at the target and restart after 1°F of drift.
- Turning a unit off or interrupting its supply stops active cooling. Room temperature drifts toward the simulated ambient temperature. Heating works in the opposite direction.
- **Power variation** now controls fluctuations independently of the thermostat. The [model assumptions](APPLIANCES.md#what-the-thermostat-models) describe the fixed ambient temperatures and room properties.

<details>
<summary>See the mini-split at its 68°F target</summary>

![A room at 68.02°F with only 16 W of indoor fan demand](docs/images/room-cutoff.png)

</details>

## 0.10.4 · Air conditioner remotes

[Release](https://github.com/Salutatorian/solar-editor/releases/tag/v0.10.4) · [Changes since 0.10.3](https://github.com/Salutatorian/solar-editor/compare/v0.10.3...v0.10.4)

Open **Appliance practice → Equipment → Power** and click the name **Mini-split** or **Window AC**. Try lowering the target. Watch the live watts on the remote and compare them with the average demand underneath it.

### Added

- Individual AC remotes with temperature, fan speed, mode, power and a test room temperature. The Zone Air mini-split also supports heating.
- Working temperature, mode and fan controls on the powered LG face. Both units show the selected temperature. Each remote has its own settings and supports undo, reset and project saves.

### Changed

- The window compressor cycles for longer when the target is colder. The mini-split adjusts input power and stops its outdoor fan when the compressor is idle. Both feed the same outlet, breaker and battery calculations as the other appliances.
- The test room stays at a chosen temperature. See [simulation assumptions](APPLIANCES.md#ac-remotes) for the modeled ranges, ratings and limits.

<details>
<summary>See the mini-split and window remotes</summary>

![Mini-split remote and indoor and outdoor units](docs/images/remote-split.png)

![Window AC remote with working front controls](docs/images/remote-window.png)

</details>

## 0.10.3 · Dark mode

[Release](https://github.com/Salutatorian/solar-editor/releases/tag/v0.10.3) · [Changes since 0.10.2](https://github.com/Salutatorian/solar-editor/compare/v0.10.2...v0.10.3)

### Added

- A **Light mode** or **Dark mode** button at the bottom right of both the editor and Equipment. It switches both windows immediately, even during a power simulation.
- Windows also offers **View → Dark mode** and an appearance setting under **Edit → Settings**.

### Changed

- Dark mode is the default. Your choice is saved on this computer, separately from your `.solar` projects.
- Menus, inspectors, diagrams, the grid and the Equipment background follow the theme. Panel finishes, wire colors, photos and power calculations stay the same. System file pickers follow the operating system.

<details>
<summary>See the roof editor and Equipment in dark mode</summary>

![Courtyard roof and properties in dark mode](docs/images/dark-editor.png)

![Appliance practice with the Power controls and colored cables in dark mode](docs/images/dark-equipment.png)

</details>

## 0.10.2 · From the roof to the outlet

[Release](https://github.com/Salutatorian/solar-editor/releases/tag/v0.10.2) · [Changes since 0.8.0](https://github.com/Salutatorian/solar-editor/compare/v0.8.0...v0.10.2)

Open **Appliance practice**, select **Power**, and turn the heater down. Watch the demand fall by 750 W with power variation off. Switch the heater off altogether and check whether solar production has overtaken demand.

![The live Appliance practice board with a combiner, inverter, three batteries and four household loads](docs/images/appliances.png)

### Added

- **Equipment** places inverters, batteries, racks and distribution boxes on a board. Choose a position along the roof or place it independently. Route local cables through entry holes and wireways.
- **Power** tracks solar production, AC demand and stored energy. Run in real time, speed up the day or jump forward. The model distinguishes battery power leads from communication links.
- **Appliances** includes a two-setting Vornado heater, a Makita sander, an LG window AC and a Zone Air mini-split. The split system moves as one assembly and draws power through its outdoor unit.
- **Eight more practice projects** take the library from seven to fifteen. On Windows, **File → Examples** opens a fresh copy even after updating only the executable. Linux and macOS now have a startup check and a link to downloads.

<details>
<summary>See the four appliance close-ups</summary>

| Window AC | Mini-split |
| --- | --- |
| ![LG louvers, control panel and cooling display](docs/images/window-ac.png) | ![Zone Air indoor head, line set and outdoor fan](docs/images/mini-split.png) |
| **Heater** | **Finishing sander** |
| ![Vornado grille, rocker and heat selector](docs/images/heater.png) | ![Makita grip, switch and sanding pad](docs/images/sander.png) |

[Appliance inputs, references and simulation limits](APPLIANCES.md)

</details>

### Changed

- Drag empty space with the left button to pan. Right-drag rotates. The wheel or a vertical middle drag zooms. Clamp hints appear on hover.
- Power runs across the equipment tabs. Variation changes the load and the energy balance together. Switch it off for repeatable fixed loads.
- The combiner supports four or six inputs. The two-pole battery breaker has separate trip, reset and switch actions.

### Fixed and removed during preview

- An empty outlet no longer creates a duplicate cord. Start at the appliance. Distribution cables share the enclosure’s bottom opening.
- Incomplete PV pairs and leads on different combiner inputs no longer contribute power. Switching off either battery breaker removes the affected supply.
- Removed the miniature trailer. The RV box retains its outlet profiles. Previously saved shore-cord loads remain usable.

<details>
<summary>Follow the equipment board from cable routing to live power</summary>

| Wireway practice | Power practice |
| --- | --- |
| ![EG4 6000XP with leads entering a horizontal channel](docs/images/wireway.png) | ![18kPV, rack and loads with live power readings](docs/images/power.png) |
| **Two-pole battery breaker** | **Six-string combiner** |
| ![Battery breaker and red trip button](docs/images/dihool.png) | ![Open combiner enclosure and internal wiring](docs/images/combiner-6.png) |

[Board guide](EQUIPMENT.md) · [Power assumptions](POWER.md) · [Battery racks](RACKS.md)

</details>

### Updating

Windows users on the official 0.8.0 build can use **Updates → Save and check**, then **Download → Install**. The updater preserves adjacent files. Download the archive for refreshed offline documentation. Linux and Mac users on 0.8.0 need the new archive to get future update notices. See the [update guide](README.md#getting-updates).

Existing roof projects still open. Projects with equipment need a version that recognizes every part on the board. Save a separate copy before sharing a project with someone on an older release.

## 0.8.0 · First public release

[Release](https://github.com/Salutatorian/solar-editor/releases/tag/v0.8.0) · [Source](https://github.com/Salutatorian/solar-editor/tree/v0.8.0)

The first release introduced the roof editor, mounts, panel catalog, draggable solar leads and time-of-day shading. Windows, Linux, Intel Mac and Apple silicon builds share the same `.solar` project format.

| Courtyard roof | Connecting a string |
| --- | --- |
| ![Solar array around a courtyard](docs/images/courtyard.png) | ![Joined panel leads](docs/images/joined-plugs.png) |

Screenshots show the Windows editor. Hardware, clearances, power and controls are simulations. Refer to the linked guides for estimates and limitations.
