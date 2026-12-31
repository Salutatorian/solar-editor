# Trace power

Click an appliance case in **Equipment**. If the appliance has no supply, the board highlights its path and marks the first stop. Choose **Trace power** to fit the route on screen and keep following that appliance while you inspect other equipment. You can also start a trace on a working appliance, extension, wall outlet, distribution box, service panel, simulated load or inverter.

![Heater #12 traced through wall outlet #18 to the tripped Break room branch on panel #9. The branch reads 0 W and the panel still supplies 150 W.](docs/images/trace-trip.png)

## Try a tripped branch

1. Open **Examples → House panel practice**. Leave the clock running and switch on the kettle while the heater is on.
2. Click the heater case, then **Trace power**. The heater and kettle share the Break room branch. At step 3, the orange **STOP** marker identifies panel #9 and the ring locates its tripped breaker. The branch reads 0 W while the Office circuit still draws 150 W.
3. Switch the kettle off. Choose **Trace #12** to return to the heater’s route if the list has collapsed. **Show stop** focuses the panel and selects the Break room slot.
4. Choose **Reset to off**, then **Turn circuit on** in the panel inspector. The heater reads **Supplied** and resumes drawing 1,500 W. With these example settings, the panel total returns to 1,650 W.

The clock matters here. A paused reading previews a trip. Advancing time latches it. See the [house panel guide](HOUSE-PANEL.md) for the circuit controls.

## Read the board

- **Numbered markers** match the rows in the trace. The number after **#** is the device ID. Select a row to inspect that device. **Fit route** brings the traced parts and cable bends back into view.
- **Solid turquoise lines** follow the modeled cables, including sections inside covers. The trace can extend past an open switch so you can see what feeds it. A **dashed line** shows the simulated link between a wall outlet and its panel slot.
- **STOP** marks the first problem found when tracing from the selected load toward its supply. **Show stop** can also take you to a parked cable end. Once you resolve a problem, the trace updates and can reveal another stop.
- **Supplied** means the simulator reports power available. An empty outlet or extension can be supplied at 0 W. Socket and branch readings appear alongside the total for their box or panel.

The trace follows the selected inverter’s battery connections, contributing solar strings and the wired utility path during import. A simulated grid has no physical wires to highlight. A missing BMS data link can block percentage-based grid charging while a connected pack can still supply energy. A timer can hold an appliance off even when its outlet is live.

At reserve, the trace distinguishes a missing solar path, insufficient sunlight and active solar recovery. It shows the charge needed before AC returns. A battery power limit, an inverter overload and a tripped house circuit have different messages. See [battery recovery](POWER.md#battery-recovery) for a worked example.

Use **End trace** or **Esc** to clear a pinned trace. During a drag, **Esc** cancels the drag first. Tracing reads the current simulation without editing the project, changing switches or resetting trips. Board edits and the simulation clock continue to work normally. The trace is a simulation aid and cannot verify real equipment or installation safety.
