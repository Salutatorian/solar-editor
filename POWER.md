# Power simulation

Select **Power simulation** beside **Equipment** on the main toolbar. Inside Equipment the same button stays at the top of the right sidebar, even when you scroll. Click it from any tool to get back to the full controls. If the controls are already open, it scrolls them to the top. **Apply** closes Equipment and commits changes to your project.

The three readings show solar power accepted by the system, AC watts delivered to all loads and charge across the active battery bank. Click **Pause** to hold the readings, or **Run** to resume at the selected speed. Switching tools keeps the same clock, board and undo history.

![A mini-split drawing 895 W with the full board delivering 1,003 W. The Power simulation button and readings stay above the remote.](docs/images/power-shortcut.png)

Open **Power practice.solar** for an EG4 18kPV or **Hybrid practice.solar** for a 12kPV. Choose **Power simulation**. Both examples start at 1× at 10 a.m. in Saipan with seven 430 W panels, an open three-bay rack and the four-outlet box. They use separate project files so you can experiment with each inverter.

![Solar power, three EG4 LL batteries and four simulated loads](docs/images/power.png)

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
2. The Air King fan and Mac mini request 150 W together. Switch the Panasonic microwave on in **Power simulation** and demand rises to 1,630 W. The status next to each switch gives the actual simulated draw. Try opening the PV switch and watch the bank discharge.
3. Click a device name to focus it. Double-click a case to open or close it. Hover over a switch for its name. Click the simulated breaker, or use the same control in the inspector. **Fit all** returns to the whole board. The four small buttons on an illuminated inverter or LL display show the home, battery and power pages.
4. **Racks** provides three through six bays. Pick a free bay to insert an LL battery. Drag batteries into other slots or out of the rack. The rack has no built-in electrical bus. Moving it carries the installed batteries with it.
5. **Appliances** includes eleven loads and a grounded extension. Drag from **PLUG** toward a numbered outlet. The cover swings open as you approach. Right-click a plug to remove the lead. Undo restores it. The metered case has an independent main switch and four branch controls.
6. Try removing a blue BMS link. Downstream battery telemetry disappears from that inverter. The power solver still accounts for any active packs that have a complete DC path. The Power pane shows the simulated state of the bank, while the inverter LCD only shows linked packs. The data ports illustrate communication, without simulating a network protocol or a pinout.
7. Choose **Apply**, then save the project. The file keeps switches, bays, links, bend locations, elapsed simulation time, stored energy per pack and energy totals. Reopening starts at 1× when a supported inverter is on. The site sun sets the starting time. Adjust the starting charge at the bottom of **Power simulation** to restart the clock.

## What drives the readings

The solver traces local connections and closed poles on the board. Each string's remote pair references its roof panels. Their DC estimate includes the site sun, panel orientation, temperature and shading. String voltage and tracker limits affect usable input. A missing conductor, open breaker or unassigned input can stop a path. Solar supplies AC demand and idle consumption. Surplus can charge active batteries. A shortfall discharges them. Watts measure the present flow, while watt-hours accumulate across simulated time.

| Simulated inverter | Continuous AC limit | PV input used for limiting |
| --- | ---: | ---: |
| [EG4 6000XP](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-6000XP-Manual.pdf#page=4) | 6 kW | 8 kW |
| [EG4 12kPV](https://eg4electronics.com/categories/inverters/eg4-12kpv-all-in-one-hybrid-inverter/) | 8 kW | 12 kW |
| [EG4 18kPV](https://eg4electronics.com/categories/inverters/eg4-18kpv-12lv-all-in-one-hybrid-inverter/) | 12 kW | 18 kW |

Three [EG4 LL 48 V batteries](https://eg4electronics.com/wp-content/uploads/2024/04/EG4-LL-48V-V2-Spec-Sheet-1.pdf#page=2) contribute 15.36 kWh nominal when active. The example starts at 30% charge. The solver uses a fixed 99% tracking factor, 93% conversion factors, rounded idle power, idealized battery sharing and a simplified charge limit. Other supported 48 V batteries use an assumed 0.5 C limit. The source includes [appliance loads](APPLIANCES.md), [rack and breaker notes](RACKS.md) and [equipment controls](EQUIPMENT.md).

## Limits

This is an off-grid desktop simulation. It requires an active battery bank. The three inverter profiles above support energy flow. The wider catalog is available for layout. The solver assigns a shared bank to the first eligible inverter. There is no grid or generator supply, real control of devices, synchronized parallel operation, thermal or chemistry model, startup surge, fault clearing, breaker timing or conductor sizing. The EV charger models demand with an assumed vehicle. The fan rotation, screens, doors and terminal geometry are illustrative. The portable box's covered sockets and electrical rating cannot be identified from the closed photo alone. A successful connection provides no evidence of installation safety.
