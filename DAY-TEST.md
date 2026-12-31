# Will it last the night?

Open **Overnight practice** under **File → Examples** on Windows or **Examples** on Linux and macOS. In **Equipment → Power** choose **Run 24 hours**. The live clock pauses while you compare two versions of the same project. You can try changes in either column. Closing the window leaves your switches, charge, room temperatures and layout intact.

![The existing battery bank reaches zero before sunrise. An extra battery carries the same loads through the night.](docs/images/day-test.png)

## Compare the same day

The example starts at 10 a.m. on 20 March in Saipan. Seven panels feed an inverter and three batteries at 30% charge. A computer runs during the day, two air conditioners cool separate rooms, and an EV charger requests power from 21:30 until 06:00. Leave **A** on **As built** and change **B**. Each row below starts from the original example.

| Change | Stored at sunrise | Time with at least one load without power |
| --- | ---: | ---: |
| As built | 0 kWh | 1 h 41 min |
| Add one matching 5.12 kWh pack | 2.03 kWh | None |
| Extend the string by two matching panels | 0 kWh | 1 h 40 min |
| Set the mini-split to 74°F instead of 68°F | 0.26 kWh | None |
| Move the same 8½ hours of EV demand to 10:00–18:30 | 1.18 kWh | None |

These rounded simulation results start from a fresh example. Live playback changes the starting instant. The original bank fills during the day, so more midday generation alone does little for this particular night. Moving the charger earlier uses solar power as it arrives. An extra pack holds more daytime energy and starts with the same charge percentage as the pack you chose.

- Drag the chart or slider to read both designs at the same site time. **Sunrise** finds the first daylight transition during the test. **First gap** jumps to the sample containing the first interruption. The row below the table gives the modeled interruption times and cause.
- Set both designs to the same AC and compare **68°F** with **74°F**. Choose **Room temperature** on the chart. Each room drifts toward ambient when the AC loses power or its schedule ends.
- Choose **Start EV charger #12 at** and select **10:00**. This shifts the run without changing its duration. If a device has several periods they all move by the same amount. The preview offers half-hour starts and the original start. Use **Schedules** to save exact minutes.
- Compare **Battery charge** and **Stored energy** when the banks differ in size. A lower percentage in a larger bank can still represent more energy.
- **Solar used** is the DC input the system accepts. **AC requested** includes scheduled loads even if the circuit is open. **AC delivered** measures actual simulated service. **Unserved energy** adds up the shortfall. If several loads go out together, their time without supply counts once.
- Open the [shade map](SHADE-MAP.md) to inspect panel-level DC before wiring and battery limits. On the board, select a device and choose [Trace power](TRACE-POWER.md) to inspect its current path.

![Temperature comparison for the same mini-split at two setpoints](docs/images/day-ac.png)

## Set a daily schedule

Open **Equipment → Power → Schedules**, or select an appliance and choose **Schedule**. Switch **Power** on, select **+ Add hours**, then set a start and end in 24-hour time. Add more periods for a split day. For a run through midnight enter a later start than end, such as **21:30** to **06:00**. The start is included and the end is excluded. Each period must have a different start and end. Overlaps are rejected.

![A charger on an overnight schedule and two air conditioners with different hours](docs/images/schedules.png)

**Save schedules** commits all changes together. **Undo** restores the previous schedules and switches. Remove every period on a device to return it to manual control. Switching it off always wins over a schedule. Apply the board and save the project to keep the changes. Projects with schedules use version 3 of the `.solar` format and require Solar Editor 0.11.0 or newer.

Schedules use the site clock even under fixed light. A time jump still includes a short run entirely between two clock readings. With a named time zone, a skipped hour is skipped and a repeated hour runs twice. **Ignore schedules** in a comparison lets switched-on appliances run all day without erasing timers.

## What the test assumes

The test advances 24 elapsed hours from the board clock. Both designs share the same sunlight and deterministic variation profile. The time axis samples at five-minute intervals and at sunrise and sunset. Each watt reading averages the preceding interval, apart from the initial instantaneous reading. In a trial the solver also splits at timer changes and uses steps up to five seconds for dynamic loads. The red bars show the union of unmet intervals. A room may request more power after an interruption because it warmed up.

**Location** uses the selected place and date. Custom, Unlimited and weather snapshots keep fixed sunlight unless you choose **Use location day** in the test. That option uses a modeled clear-sky day at the saved coordinates. A fixed light or a polar day may have no sunrise in the next 24 hours.

Virtual packs repeat the selected connected pack's capacity, modeled power limits and initial charge percentage. Extra modules repeat the last module's voltage, light and shade on the chosen series string. Crossing the simulated voltage window removes that string's contribution. The comparison does not place hardware, recalculate shadows from imagined panels, or verify real equipment compatibility. The [off-grid model](POWER.md) and [room assumptions](APPLIANCES.md) apply. One simulated day cannot predict long-term performance or validate a real installation.
