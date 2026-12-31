# <img src="docs/images/solar-editor.png" width="31" height="31" alt=""> Solar Editor

Build a solar array one part at a time. Lay rails across a roof, line up the panels, then look underneath to connect the leads. Move the sun from morning to evening and see which panels fall into shade.

[**Download Solar Editor**](https://github.com/Salutatorian/solar-editor/releases/latest) · [Illustrated changelog](CHANGELOG.md) · [Report a bug](https://github.com/Salutatorian/solar-editor/issues/new/choose) · [Windows guide](WINDOWS.md) · [Contribute](CONTRIBUTING.md)

![A 22-panel courtyard array in the Windows editor with dark mode enabled](docs/images/dark-editor.png)

Solar Editor starts in **dark mode**. Use the bottom-right **Light mode** or **Dark mode** button in either the main editor or Equipment. Both windows switch together. The app remembers your choice on this computer. Sharing a project leaves the other person’s theme alone. Windows also has **View → Dark mode** and **Edit → Settings**.

## Download

Choose the archive for your computer. The main builds include the runtime. The [latest release](https://github.com/Salutatorian/solar-editor/releases/latest) also includes SHA-256 checksums.

| Computer | Download | Start the app |
|---|---|---|
| Windows x64 | [Windows ZIP](https://github.com/Salutatorian/solar-editor/releases/latest/download/SolarEditor-Windows.zip) | Extract and run `SolarEditor.exe`. Requires OpenGL 3.3. |
| Linux x64 | [Linux tar.gz](https://github.com/Salutatorian/solar-editor/releases/latest/download/SolarEditor-Linux-x64.tar.gz) | Extract and run `./SolarEditor/SolarEditor` in a desktop session with X11 or XWayland. |
| Mac with an M-series chip | [Apple silicon ZIP](https://github.com/Salutatorian/solar-editor/releases/latest/download/SolarEditor-macOS-AppleSilicon.zip) | Unzip and move **Solar Editor.app** to Applications. |
| Mac with an Intel processor | [Intel ZIP](https://github.com/Salutatorian/solar-editor/releases/latest/download/SolarEditor-macOS-Intel.zip) | Unzip and move **Solar Editor.app** to Applications. |

The smaller [Windows Light ZIP](https://github.com/Salutatorian/solar-editor/releases/latest/download/SolarEditor-Light.zip) requires .NET 10 Desktop Runtime x64. Mac builds are ad hoc signed and have no Apple notarization. macOS may block the first launch. Windows builds have no publisher certificate.

## A first project

1. Open **Rail practice** from **File → Examples** on Windows or **Examples** on Linux and macOS.
2. In **Panels**, start placing a bare panel. Hold **Shift** beside the first frame to line up the edge. Press **Esc** when finished.
3. In **Mounts**, place a mid clamp at the joint, then seat it. Use **Clamp contact** to inspect a close-up.
4. Open **Wiring practice**. In **Wiring**, drag a free positive plug to a negative plug. Try a longer extension if the leads fall short. Right-click a cable to disconnect it.
5. Change the hour under **Sun** and compare the estimated output in **Stats**. Save a copy as a `.solar` file.

Left-drag empty space to pan, right-drag to orbit, and scroll or drag the middle button vertically to zoom. Delete or Backspace removes a selection. Use Ctrl+Z to undo, or Command+Z on Mac.

## Will it last the night?

Open **Overnight practice** from the examples and choose **Power simulation → Run 24 hours**. Compare the existing design with an extra battery. Click **Sunrise** to see how much charge remains or **First gap** to find out when a load lost power. Then try extending the solar string by two panels, or compare the mini-split at **68°F** and **74°F**.

![Battery charge and a simulated supply interruption before sunrise](docs/images/day-test.png)

- [Set daily schedules and compare upgrades](DAY-TEST.md). Move EV charging into daylight and run the same day again.
- [Map shade loss](SHADE-MAP.md). Open **Stats → Shade map** and pin the result before moving a panel.
- [Build a house panel](HOUSE-PANEL.md). Name circuits, add breakers and link separate wall outlets in **Equipment → House & RV**.
- [Trace power](TRACE-POWER.md). In **House panel practice**, turn on the kettle with the heater running, then click the heater to find the tripped circuit.

## What happens when the batteries run out?

Open **Grid backup practice** and choose **Power simulation → Inverter settings**. Click **Simulate outage**. The grid meter drops to zero and the appliances pause. In the morning sun the bank keeps charging. Speed up the clock to see AC return at **20%**, or click **Restore supply** to bring the grid back sooner.

![Grid backup practice with the inverter's reserve, AC restart, grid charging and outage controls](docs/images/inverter-settings.png)

Grid charging starts **off** in existing designs. To try it without changing a layout, choose **Simulated grid** on an inverter with no grid leads. [How battery recovery and grid charging work](POWER.md#battery-recovery)

All 17 earlier examples still open. The new example, saved inverter settings and active recovery cycles require Solar Editor 0.12.0 or later. [Project compatibility](EQUIPMENT.md#saving-and-limits)

## Equipment board

Choose **Power simulation** beside **Equipment** to open the live controls directly. Solar watts, AC output and battery charge stay visible above the equipment sidebar. Click **Power simulation** there to return from any device or tool without closing the board. [See the controls](POWER.md)

Open **Appliance practice** to run a mini-split, window AC, heater and finishing sander from one simulated solar system. On Mac or Linux, click **Equipment** after opening the example. In **Power simulation**, select **Heater** and switch to low heat. Watch the AC demand fall and check whether the batteries are still discharging. Select **Mini-split** or **Window AC** to open its [remote](APPLIANCES.md#ac-remotes), change the temperature or fan speed, and watch the live watts. Set **68°F** and select **60×** to [watch the room cool](APPLIANCES.md#try-a-cooling-cycle). Switch the unit off to watch it warm up again.

Open **Power practice** for an EG4 18kPV, or **Hybrid practice** for a 12kPV. Choose **Power simulation** to watch a wired three-battery rack charge, try the appliance switches and advance the simulated day. See [Power and controls](POWER.md) for assumptions and supported hardware. These examples require 0.10.1 or later. They run at 1× by default. Use **Pause** to hold the clock. Switching **Power variation** off removes fluctuations while the thermostat continues to run.

Try **RV practice** and **House practice** to compare a mixed-outlet box with a separate split-phase home panel. The [appliance guide](APPLIANCES.md) describes household loads, the TT-30 cord and the Level 2 charging scenario.

Open **Wireway practice** and choose **Equipment** to inspect an EG4 6000XP and move the local cables. The [board guide](EQUIPMENT.md) covers dragging a jacket into a trough and setting up the invisible link to the roof. This feature requires version 0.9 or later.

![Open service compartment and a pair of local cables in a covered channel with the lid removed](docs/images/wireway.png)

## Inside the editor

| A clamp resting on two frames | Connected solar plugs |
|---|---|
| ![Mid clamp over the raised lips of two panels](docs/images/mid-contact.png) | ![Mated connectors on black leads with a small polarity band](docs/images/joined-plugs.png) |
| **Morning sun** | **Evening sun** |
| ![Practice frames at 09:00 in Nairobi](docs/images/morning-sun.png) | ![The same frames at 17:00](docs/images/evening-sun.png) |

![String statistics alongside a practice layout](docs/images/string-stats.png)

The screenshots above show the Windows edition.

### Linux and macOS

![Separate roofs in the portable desktop interface with Sydney sunlight at 15:00](docs/images/portable.png)

The portable edition uses Avalonia and software rendering. It shares the Windows project format, solar calculations, catalog, placement rules and cable model. Open **Examples → Separate roofs** to try the Sydney layout shown here. Choose **Sun**, change the time, then select **Use clear sky**.

Windows has additional tools for drawing and tracing custom roof outlines, detailed hardware previews and wire guides. The portable edition opens existing custom roofs and offers editable presets.

## Getting updates

Windows 0.8.0 and later can check for stable releases on startup. Use **Updates → Save and check**, then **Download** and **Install**. Only the executable changes. From 0.10.2, the new examples also travel inside the executable. **File → Examples** starts a fresh copy, leaving your projects and extracted examples alone.

Mac and Linux users on 0.8.0 can get this update from [GitHub Releases](https://github.com/Salutatorian/solar-editor/releases/latest). From 0.10.2, **Updates** can check for a newer release and open the download page. Quit the app, unpack the matching archive and replace the application. Keep personal projects outside the application folder. On all platforms, turn off the startup check in **Updates** to check manually.

## Data and limits

- Includes 22,244 panel entries. Estimated sizes and incomplete rear specifications are marked in the catalog. A missing frame depth uses an illustrative 44 mm default.
- Projects are stored locally. Location searches and weather requests use online services. Optional manufacturer images on Windows are fetched from their source sites.
- [Equipment and wireways](EQUIPMENT.md) covers the EG4 example, the [inverter catalog](INVERTERS.md), [storage and protection](STORAGE.md), short string links and local cable routing. Equipment projects require version 0.9 or later.
- This is a layout simulator. Check [roof coverings](COVERINGS.md), [attachment rules](MOUNT-FIT.md), [clamp geometry](CLAMPS.md), [regional roof examples](ROOF-REFERENCES.md) and [sources](REFERENCES.md) for the model assumptions. A simulated fit does not certify structural strength, electrical safety or a manufacturer-approved installation.

## Build from source

Install the .NET 10 SDK. From a checkout, run the portable app on Linux, macOS or Windows.

```sh
dotnet run --project Portable -c Release
dotnet run --project Portable -c Release -- --check
dotnet run --project Portable -c Release -- --smoke
```

The smoke test opens a desktop window and closes it after checking the editing tabs. On Windows, run the full editor and the model tests with the following commands.

```powershell
dotnet run --project SolarEditor.csproj -c Release
dotnet run --project tests/NavigationChecks.csproj -c Release
```

[MIT license](LICENSE) for the project code. Bundled libraries and data retain their own terms in the [third-party notices](NOTICE.txt) and [portable dependency notices](https://github.com/Salutatorian/solar-editor/blob/main/Portable/THIRD-PARTY.txt). The portable archives include these dependency notices in `THIRD-PARTY.txt`.
