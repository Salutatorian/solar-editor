# Power simulation

Select **Power simulation** beside **Equipment** on the main toolbar. Inside Equipment the same button stays at the top of the right sidebar, even when you scroll. Click it from any tool to get back to the full controls. If the controls are already open, it scrolls them to the top. **Apply** closes Equipment and commits changes to your project.

The three readings show solar power accepted by the system, AC watts delivered to all loads and charge across the active battery bank. Click **Pause** to hold the readings, or **Run** to resume at the selected speed. Switching tools keeps the same clock, board and undo history.

![A mini-split drawing 895 W with the full board delivering 1,003 W. The Power simulation button and readings stay above the remote.](docs/images/power-shortcut.png)

Open **Power practice.solar** for an EG4 18kPV or **Hybrid practice.solar** for a 12kPV. Choose **Power simulation**. Both examples start at 1× at 10 a.m. in Saipan with seven 430 W panels, an open three-bay rack and the four-outlet box. They use separate project files so you can experiment with each inverter.

![Solar power, three EG4 LL batteries and four simulated loads](docs/images/power.png)

## Battery recovery

Try **Appliance practice**. Let the bank run down overnight with the heater and both air conditioners switched on. Once the sun comes up, check **Solar**, **AC out** and **Charging**. You can see charging watts even when AC output is zero.

![At 08:00 the example accepts 853 W of solar and stores about 720 W with AC paused](docs/images/pv-recovery.png)

In **Power simulation → Inverter settings**, **Reserve** determines when the bank stops discharging. **Restart AC** determines when the inverter tries the appliances again. Keeping these levels apart gives the batteries time to recover. Existing projects use 0% and 10% of simulated usable energy by default. Zero on this meter means the model has run out of usable energy. It says nothing about the voltage or protection state of a physical battery.

| What you see | What the simulation is doing |
| --- | --- |
| Waiting for solar | A PV path exists. The light is too weak to cover idle power. |
| At reserve · Check PV inputs | No usable string reaches this inverter. Check the simulated PV switch, both leads, string assignment and tracker window. |
| PV charging | AC loads are paused. The bank receives available solar after losses. Keep the clock running until the restart percentage. |
| Battery power limit | The packs cannot supply enough watts even though they may still hold energy. Available solar can keep charging them. Reduce demand or use the day test to compare another pack. |
| AC overload or tripped circuit | Use **Trace power** on a load. An inverter or inline AC overload stops that inverter in this model. A tripped house branch isolates its own outlets. |

## Grid charging

Open **Grid backup practice** to start with a wired utility input, three reporting packs and an EG4 18kPV. The example starts at 5%. **Power simulation → Inverter settings** shows a 10% reserve, 20% AC restart, 20% grid start, 40% grid stop and 2,000 W AC charging limit.

![The grid source, two charge thresholds and watt limit in the equipment inspector](docs/images/inverter-settings.png)

Click **Simulate outage**. Grid import falls to zero. At this starting charge the appliances pause and PV keeps charging. **Restore supply** brings back utility support. The grid meter can exceed the charge limit because it includes appliance demand and inverter overhead. A zero watt charging limit still permits support for the loads.

Choose a source per inverter and press **Save settings**. **Apply** the board and save the project to keep the policy, charge cycle and accumulated grid energy.

- **Off** is the default. The solver never adds a utility supply automatically.
- **Simulated grid** lets you try the thresholds with no GRID lines attached. Even one attached GRID line blocks this shortcut.
- **Wired grid** follows the modeled utility source, both phases, switches, breakers and return paths. Because the editor gives each inverter just one neutral and earth pair, the example shares those logical nodes with a complete load circuit. This is a software convention.

At or below **Start**, a valid source and a complete reporting chain allow a charge request. It stays active until **Stop**. A temporary interruption can suspend a request. A replacement bank starts with its own state. A missing data link blocks percentage-based grid charging while a complete DC circuit can still serve loads and charge from solar. The editor does not simulate voltage-based control.

The 6000XP profile transfers load to the utility during a charge request and uses PV toward the charging budget. The 12kPV and 18kPV profiles use solar for the loads first, then limit the AC charger separately within the shared battery limit. The editor models a single all-day availability window. Manufacturer references include [6000XP operating modes](https://eg4electronics.com/wp-content/uploads/2024/04/EG4%C2%AE-6000XP-Monitoring-System-Working-Modes.pdf#page=5), [12kPV charge controls](https://eg4electronics.com/wp-content/uploads/2024/05/EG4%C2%AE-12kPV-Device-Monitoring-Settings-Guide.pdf#page=22) and [18kPV operating settings](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-18KPV-12LV-Manual.pdf#page=49).

## Try a full day

Choose **Power simulation → Run 24 hours**. [Overnight practice](DAY-TEST.md) shows a shortfall before sunrise, compares stored energy and lets you change the timing of EV demand. A [shade map](SHADE-MAP.md) estimates how much panel DC the roof loses before the inverter and battery limits apply.

For a board with individually named circuits, open [House panel practice](HOUSE-PANEL.md). Select an appliance and use [Trace power](TRACE-POWER.md) to see its supply path and any interruption.

## Appliance practice

This example has four connected loads. Pause the clock, turn variation off in **Power simulation**, and reset both AC remotes. Check for an initial 3,052 W. Click **Heater**, then switch to low heat. The total should fall to 2,302 W. Turn the heater off and it falls to 1,552 W. Turn variation back on and advance the clock to see the effect of cooling cycles and changing tool demand on battery energy. See the [appliance guide](APPLIANCES.md) for inputs and assumptions.

## House and RV service

Open **RV practice.solar** for the mixed-outlet box in the second reference photo or **House practice.solar** for the separate home panel. Both start with a simulated Level 2 charger, a computer and a fan drawing about 5.9 kW together. With **Power variation** off, turning off outlet 4 drops demand from 5,910 W to 150 W. Outlet 3 is empty. The **House & RV** toolbar category contains both panels.

![Distinct socket faces in the RV power box](docs/images/rv-sockets.png)

The cabinet layouts are illustrative. The contact profiles follow the outlet families in [Eaton's power pedestal catalog](https://www.eaton.com/content/dam/eaton/products/backup-power-ups-surge-it-power-distribution/temporary-power-panels/power-pedestals-v1-t5-ca08100002e.pdf#page=6). The photo alone cannot establish the ratings of that specific assembly.

| Outlet | Simulated receptacle | Supply and compatible loads |
| --- | --- | --- |
| 1 and 2 | 5-20R | Ordinary 120 V loads on opposite legs, including the extension |
| 3 | TT-30R | Optional TT-30 shore cord with a simulated 1,200 W load |
| 4 | 14-50R | 240 V Lectron Explorer preset, 5,760 W |

The service panels require both modeled supply legs from the same inverter and complete neutral and protective earth paths. The simulator distinguishes the household, RV and EV plugs, including when an extension is present. Each outlet has its own switch. Overloading a simulated AC path suppresses output until demand falls. Switching off an unused generator control has no effect on this off-grid scenario.

The 14-50R profile is 50 A class. Four contacts alone do not identify it. A [14-30R](https://leviton.com/products/55054-p00) has four contacts too. The editor renders bulkier molded plugs and thicker multi-core jackets for the RV and EV cords. **Cables** displays an illustrative diameter affected by the connector family and conductor setting. The drawing never determines a safe cable size. Real selection depends on current, cable construction, insulation, installation, temperature and other conditions.

## Live readings

**Power variation** is on in the new examples. It changes simulated appliance demand over time. Location sun also receives an illustrative moving cloud profile from 82% to 100% of the calculated solar input. Custom, unlimited and fixed weather lighting remain unchanged. The same profiles feed the meters, branch limits, battery energy and outlet watts. The waves repeat from elapsed simulated time and survive save and reopen. Room temperatures continue changing while the clock runs, even with variation disabled. Check the [thermostat guide](APPLIANCES.md#try-a-cooling-cycle) for cooling, heating and passive temperature changes.

## Try the equipment

1. With a supported inverter on, Equipment runs at 1× across tabs. The toolbar lets you pause or resume. Choose a speed from 1× through 3,600×. Use **+15 min** or **+1 hour** to advance and pause. Location mode follows local time, including night. A custom sun, weather snapshot or unlimited sun holds its lighting constant while energy accumulates.
2. With **Power variation** off in **Power practice**, the Air King fan and Mac mini request 150 W together. Switch the Panasonic microwave on in **Power simulation** and demand rises to 1,630 W. The status next to each switch gives the actual simulated draw. Try opening the PV switch and watch the bank discharge.
3. Click a device name to focus it. Double-click a case to open or close it. Hover over a switch for its name. Click the simulated breaker, or use the same control in the inspector. **Fit all** returns to the whole board. The four small buttons on an illuminated inverter or LL display show the home, battery and power pages.
4. **Racks** provides three through six bays. Pick a free bay to insert an LL battery. Drag batteries into other slots or out of the rack. The rack has no built-in electrical bus. Moving it carries the installed batteries with it.
5. **Appliances** includes eleven loads and a grounded extension. Drag from **PLUG** toward a numbered outlet. The cover swings open as you approach. Right-click a plug to remove the lead. Undo restores it. The metered case has an independent main switch and four branch controls.
6. Try removing a blue BMS link. Downstream battery telemetry disappears from that inverter. The power solver still accounts for any active packs that have a complete DC path. The Power pane shows the simulated state of the bank, while the inverter LCD only shows linked packs. The data ports illustrate communication, without simulating a network protocol or a pinout.
7. Choose **Apply**, then save the project. The file keeps switches, bays, links, bend locations, elapsed simulation time, stored energy per pack and energy totals. Reopening starts at 1× when a supported inverter is on. The site sun sets the starting time. Adjust the starting charge at the bottom of **Power simulation** to restart the clock.

## What drives the readings

The solver traces local connections and closed poles on the board. Each string's remote pair references its roof panels. Their DC estimate includes the site sun, panel orientation, temperature and shading. String voltage and tracker limits affect usable input. A missing conductor, open breaker or unassigned input can stop a path. Solar supplies AC demand and idle consumption. Surplus can charge active batteries. A shortfall discharges them. Watts measure the present flow, while watt-hours accumulate across simulated time.

| Simulation profile | Continuous AC output | PV cap | Tracker window | Grid import cap | AC charge setting cap | Idle estimate |
| --- | ---: | ---: | --- | ---: | ---: | ---: |
| [EG4 6000XP](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-6000XP-Manual.pdf#page=4) | 6 kW | 8 kW | 120–385 V | 9 kW | 5.5 kW | 50 W |
| [EG4 12kPV](https://eg4electronics.com/wp-content/uploads/2024/05/EG4%C2%AE-12kPV-Spec-Sheet.pdf#page=2) | 8 kW | 12 kW | 120–500 V | 8 kW | 8 kW | 55 W |
| [EG4 18kPV](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-18KPV-12LV-Spec-Sheet.pdf#page=3) | 12 kW | 18 kW | 140–500 V | 12 kW | 12 kW | 70 W |

These are solver ceilings. The app uses conservative AC charge and import caps, a fixed 99% tracker factor, 93% conversion factors and rounded idle power. The editor generalizes the separate cutoff and return levels described in the [6000XP specifications](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-6000XP-Inverter-Spec-Sheet.pdf#page=3). Editable percentages are simulation choices.

For panels in series, the weakest modeled current limits the string. Parallel strings on one tracker share an operating voltage. The solver tries their nominal maximum-power voltages and retains the best combined result after tracker limits. A completely dark string contributes no current. This rectangular approximation simplifies the [mismatch behavior described by Sandia](https://pvpmc.sandia.gov/modeling-guide/3-dc-array-iv/mismatch-losses/). It omits full current–voltage curves, bypass-diode behavior and startup transients. The [shade map](SHADE-MAP.md) measures DC shade loss before these limits.

## Battery profiles

Three active EG4 LL packs hold 15.36 kWh in the model. In **Power practice** they start at 30%. The solver shares charging according to free space and discharge according to energy remaining, respecting each pack's own ceiling. If an uneven bank loses AC because one pack empties, that pack must recover to its restart percentage before supplying power again. The other packs can still cover a smaller load.

The table shows per-pack simulation limits derived from published continuous ratings or nominal voltage times current. Short-duration peaks are excluded. Only the EG4 groups listed here have logical BMS data links in this release.

| Battery references | Stored kWh | Charge / discharge kW |
| --- | ---: | ---: |
| EG4 [LL 48 V](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-LL-48V-V2-Spec-Sheet-1.pdf#page=2), [LifePower4 V2](https://eg4electronics.com/wp-content/uploads/2024/06/EG4-LifePower4-Spec-Sheet.pdf#page=2), [Auto ID](https://eg4electronics.com/wp-content/uploads/2025/12/EG4-LifePower4-48V-V2-Auto-ID-BMS-Protocol-SR-48-100-LP4-IN-03-Spec-Sheet.pdf) and [WallMount Indoor 100 Ah](https://eg4electronics.com/wp-content/uploads/2024/12/100Ah-Indoor-WallMount-User-Manual.pdf#page=4) | 5.12 | 5.12 / 5.12 |
| EG4 [WallMount All Weather 280 Ah](https://eg4electronics.com/wp-content/uploads/2025/09/EG4-WallMount-All-Weather-Battery-User-Manual.pdf#page=3) | 14.3 | 7.168 / 7.168 |
| EG4 WallMount 314 Ah [outdoor](https://eg4electronics.com/wp-content/uploads/2025/04/EG4-Outdoor-314Ah-WallMount-Battery-User-Manual.pdf#page=8) and [indoor](https://eg4electronics.com/wp-content/uploads/2025/10/EG4-WallMount-314Ah-Indoor-Battery-Quick-Start-Guide.pdf#page=3) | 16 | 8 / 10.2 |
| Pylontech [US3000C](https://en.pylontech.com.cn/profile/upload/2024/09/25/RESS-Installation%20Manual-US3000C%205PMPA08-00222_V1.0_20240925124107A057.pdf#page=10), recommended current | 3.552 | 1.776 / 1.776 |
| Pylontech [US5000](https://en.pylontech.com.cn/profile/upload/2024/09/25/RESS-Installation%20Manual-US5000%20US5000-B%205PMPA08-00219_V1.0_20240925124144A058.pdf#page=11) | 4.8 | 4.8 / 4.8 |
| Deye [RW-G10.6](https://deyeess.com/wp-content/uploads/2025/12/30240301005264_-RW-G10.6-%E4%BD%BF%E7%94%A8%E8%AF%B4%E6%98%8E%E4%B9%A6-DEYE-V02.pdf#page=29) | 10.64 | 5.12 / 5.12 |
| Deye [RW-F16](https://deyeess.com/wp-content/uploads/2026/02/Deye-ESS-User-Manual-RW-F16-EU-DEEN-With-Wheel-V01.pdf#page=31) | 16 | 8.192 / 8.192 |
| Victron [Lithium NG 51.2 V 100 Ah](https://www.victronenergy.com/upload/documents/Datasheet-Lithium-NG-batteries-12%2C8V-25%2C6V-51%2C2V-EN-.pdf#page=2) | 5.12 | 5.12 / 5.12 |

## How we checked it

The [recovery checks](https://github.com/Salutatorian/solar-editor/blob/v0.12.0/tests/InverterRecoveryTests.cs) exercise depletion, separate restart and grid thresholds, a lost input, rejoining a nearly empty pack and saving during recovery. The [power checks](https://github.com/Salutatorian/solar-editor/blob/v0.12.0/tests/EnergyAuditTests.cs) cover the twelve pack profiles, BMS interruptions, transfer during compressor operation, phase limits, uneven PV strings and the clock. [Grid path checks](https://github.com/Salutatorian/solar-editor/blob/v0.12.0/tests/GridPathTests.cs) break individual links. [Day tests](https://github.com/Salutatorian/solar-editor/blob/v0.12.0/tests/DayTestTests.cs) integrate the curves and cover short timers and missing supply.

For a timing check, each of four unmodified examples ran for the same 24 hours using one-second calls and one full-day jump. Rounded final energy in Wh from the Windows test build follows. Differences reflect the sunlight sampling interval. These are software comparisons, independent of any measured system.

| Example | One-second playback | Full-day jump |
| --- | ---: | ---: |
| Appliance practice | 1,007.45 | 1,007.01 |
| Grid backup practice | 4,797.72 | 4,797.67 |
| Overnight practice | 2,871.53 | 2,871.25 |
| House panel practice | 1,579.20 | 1,579.19 |

The automated suite also compares 30-second playback with a full-day jump on each example. See the [build instructions](README.md#build-from-source) to rerun it.

## Limits

The three inverter profiles above require an active battery bank in this app. The wider catalog is available for layout. A shared bank belongs to the first eligible inverter. The solver omits grid export, generators, battery-free operation, synchronized parallel inverters, battery chemistry, pack temperatures, BMS shutdown and wake-up protocols, startup surges, fault clearing, breaker timing and conductor sizing. It never controls real devices. See [appliances](APPLIANCES.md), [racks and breakers](RACKS.md) and [equipment controls](EQUIPMENT.md) for other assumptions.

The EV charger assumes a vehicle is present. The fan, screens, doors and terminal geometry are illustrative. The portable box's covered sockets and electrical rating cannot be identified from the closed photo alone. A simulated connection or result cannot establish installation safety.
