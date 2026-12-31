# Build a house panel

![Open house panel and editable circuits on the equipment board](docs/images/house-panel.png)

Open **Examples → House panel practice** for a working solar example. The fan and computer share the Office circuit through separate wall plates. The heater and kettle share a duplex outlet in the Break room. A two-pole circuit serves the garage charger.

With the example's initial settings, Office draws 150 W and the heater draws 1,500 W. Switch on the kettle while the heater is on. Break room requests 3,000 W, which exceeds its simulated 20 A threshold at 120 V. The breaker trips, the two appliances lose power and Office keeps running. Select the Break room breaker to see its state. Turn off the kettle, choose **Reset to off**, then **Turn circuit on**.

**House practice** and **RV practice** still use their original four-outlet models. Existing projects retain their fixed outlets and switch settings.

## Start with an empty panel

1. In **Equipment → House & RV**, choose **Siemens · House panel · PN3030B1100C** and **Add to board**. The panel opens with an off main and 30 empty spaces. **Try House panel practice** on an empty board loads the equipment from the example without replacing your site. Its remote solar pair starts unassigned so that the sample can run on batteries on any site.
2. Select an empty space on the panel face, in the numbered list or in the two-column directory. Choose a breaker, enter a circuit name and select **Add breaker**. The new handle starts off. Odd numbers run down the left column and even numbers down the right. Two-pole breakers occupy two adjacent rows in one column. Both rows select the same circuit.
3. Use the selected circuit's outlet button to add a wall plate. Repeat to put several plates on one circuit. The plate shows its panel ID and first space number. Drag its edge to move it, or enter board coordinates and choose **Move**. Drag an appliance plug onto a socket. Use **View circuit and add outlets** to return to the panel.
4. Use the main and circuit controls in the inspector or click their handles on the open panel. **Focus** or **F** brings the selection closer. **Remove trim · Show AC input** exposes the simulated input points in the editor. **Refit trim** restores the door and its directory. Opening or closing the door does not switch power.
5. Choose **Apply** and save the project. Board edits, outlet assignments, names and switches support undo and redo. The full name is in the inspector. The small printed directory abbreviates long names.

An outlet can also be added directly from **House & RV**. It starts unassigned. Select the plate, choose a compatible circuit, then **Apply circuit link**. Select **Unassigned** to detach it. Removing a breaker or the entire panel keeps the affected wall plates and their appliance plugs on the board but removes their links. Reusing a space does not energize those plates.

## What the simulator represents

| Editor choice | Simulated plate | Example load |
| --- | --- | --- |
| 15 A single pole | 120 V duplex 5-15R | Fan or computer |
| 20 A single pole | 120 V duplex 5-15R or 5-20R | Heater or kettle |
| 20, 30, 40 or 50 A two pole | 240 V single 14-50R | Level 2 charger, 24 A scenario |

These are editor options for exploring demand and overloads. The connector, breaker and appliance choices do not establish physical compatibility or safe ratings for an installation.

- Each plate has a virtual link to one panel and circuit. The link follows the plate when it moves. **Trace power** follows the plug, outlet, breaker and supply. Both sockets on a duplex share the same breaker.
- Supply comes from the editor's supported split-phase inverter model and its simulated battery bank. The panel creates no energy. A missing feed, open switch, unavailable inverter or depleted bank can leave a plate without power.
- The model assigns alternating rows to L1 and L2. A two-pole load shares its demand across both legs. The solver adds every plate's demand on each branch, including loads through extension cords. It uses unity power factor and an instantaneous threshold. An overloaded branch opens independently. The upstream inverter's own power and per-leg limits still apply.
- A paused reading previews an overload without changing the saved state. Advancing the simulation latches the trip, including one caused by a scheduled load. The trip remains after demand falls and survives saving and reopening. The first reset moves the handle to off.
- The 100 A main is a manual switch. The simulation does not model fault currents, interrupting capacity, panel construction, grounding, conductor sizing, protective coordination or code compliance.

## Cabinet reference

The [Siemens PN3030B1100C cut sheet](https://cache.industry.siemens.com/dl/files/396/109792396/att_1051507/v1/SIE_SS_LC_PN3030B1100C-W.pdf?download=true#page=1) identifies the gray 100 A model with 30 full spaces and shows its enclosure and trim separately. The editor uses the 15.50 × 27.13 in trim face and 14.25 × 26.00 × 3.88 in enclosure proportions. The left-hinged door, recessed face, latch, directory, switches, cutouts, interior and feed points are illustrative 3D geometry. This is a simulation aid only.
