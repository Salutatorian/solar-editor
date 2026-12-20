using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SolarEditor;

partial class Studio
{
    View? skyReturn;
    sealed record SunPreview(Project Owner, Sky Original, Project Display);
    SunPreview? sunPreview;
    bool PreviewingSun => sunPreview is { } frame && frame.Owner == project &&
        ReferenceEquals(frame.Original, project.Sun);
    Project PreviewSkyProject => PreviewingSun ? sunPreview!.Display : project;

    View SunCamera(Sky sky)
    {
        if (skyReturn == null) return project.Camera;
        var direction = sky.At();
        if (direction.Sun.Y <= 0) return skyReturn;
        var eye = skyReturn.Eye;
        eye.Y = Math.Max(eye.Y, project.Roofs.Select(r => r.Height + r.Rise).DefaultIfEmpty(0).Max() + 12);
        var target = eye + direction.Sun * 2;
        return new(-direction.BearingDegrees, -Math.Min(direction.Altitude, 89.95f), 2, target.X, target.Y, target.Z);
    }

    void ApplySky(Sky next)
    {
        if (next == project.Sun) return;
        Edit(() =>
        {
            project.Sun = next;
            project.Camera = SunCamera(next);
        });
    }

    void SunPanel()
    {
        var sky = project.Sun;
        Heading("Sun & weather");
        var look = Btn("Look at sun", () =>
        {
            skyReturn ??= project.Camera;
            project.Camera = SunCamera(project.Sun);
            Refresh();
        });
        var back = Btn("Back to roof", () => { project.Camera = skyReturn ?? new(); skyReturn = null; Refresh(); });
        back.IsEnabled = skyReturn != null;
        Row(look, back);

        void LocalTime()
        {
            if (sky.Mode == Mode.Weather && sky.WeatherTime is DateTime stamp)
            {
                // Preserve the snapshot instant when the manual offset differs from the weather service.
                var utc = stamp.AddHours(-(sky.WeatherOffset ?? sky.Offset));
                ApplySky(sky.AtUtc(utc));
            }
            else ApplySky(sky.AtLocal(sky.Time));
        }

        Add(Choice(["Custom sun", "Location · clear sky", "Current weather", "Unlimited sun"],
            (int)sky.Mode, index =>
            {
                if (index < 0 || index == (int)sky.Mode) return;
                if ((Mode)index == Mode.Location) LocalTime();
                else ApplySky(sky with { Mode = (Mode)index, Local = sky.Time });
            }));
        if (sky.Mode != Mode.Location)
            Add(Btn("Set local time · clear sky", LocalTime));

        look.IsEnabled = sky.At().Sun.Y > 0;
        if (sky.Mode == Mode.Unlimited)
        {
            Label("Full rated output");
            Hint("Each module delivers its rated watts at 1,000 W/m² and 25 °C cell temperature. Orientation, shadows and weather have no effect on output.");
            return;
        }

        TextBlock? stampLabel = null;
        if (sky.Mode != Mode.Custom)
        {
            Label(sky.Place);
            if (sky.Mode == Mode.Weather && sky.WeatherTime is null)
                Hint("Showing a clear-sky estimate until you fetch current weather.");
            stampLabel = Text("", 12, false, Muted);
            Add(stampLabel);
        }
        var reading = Text("", 13, true);
        reading.Margin = new(0, 5, 0, 2);
        Add(reading);
        var angles = Text("", 12, false, Muted);
        angles.TextWrapping = TextWrapping.Wrap;
        Add(angles);
        void Readout(Sky value)
        {
            var light = value.At();
            look.IsEnabled = light.Sun.Y > 0;
            bool weather = value.Mode == Mode.Weather && value.WeatherTime.HasValue;
            var stamp = weather ? value.WeatherTime!.Value : value.Time;
            float offset = weather ? value.WeatherOffset ?? value.Offset : value.Offset;
            if (stampLabel != null) stampLabel.Text = $"{stamp:dd MMM yyyy  ·  HH:mm}   UTC{offset:+0.##;-0.##;+0}";
            reading.Text = $"{light.Ghi:0} W/m² horizontal   ·   {light.Temp:0.#} °C";
            angles.Text = $"Azimuth {light.BearingDegrees:0.#}°   ·   Elevation {light.Altitude:0.#}°\n" +
                (look.IsEnabled ? $"Direct normal {light.Dni:0}   ·   Diffuse {light.Dhi:0} W/m²" : "Sun below the horizon at this time.");
        }
        Readout(sky);
        if (sky.Mode == Mode.Custom)
        {
            SunCustom(sky);
            return;
        }
        if (sky.Mode == Mode.Weather) SunWeather(sky);
        else SunClock(sky, Readout);
        SunLocation(sky);
    }

    void SunCustom(Sky sky)
    {
        Label("Direction");
        Hint("Azimuth runs clockwise from north. East is 90° and south is 180°.");
        var azimuth = SunAngle("Azimuth (°)", sky.Azimuth, 360);
        var elevation = SunAngle("Elevation (°)", sky.Elevation, 90);
        Label("Irradiance & air");
        var direct = Number("Direct normal (W/m²)", sky.Direct);
        var diffuse = Number("Diffuse horizontal (W/m²)", sky.Diffuse);
        var ambient = Number("Air temperature (°C)", sky.Ambient);
        Add(Btn("Apply sun", () =>
        {
            var next = sky with
            {
                Azimuth = Read(azimuth, 0, 360),
                Elevation = Read(elevation, 0, 90),
                Direct = Read(direct, 0, 3000),
                Diffuse = Read(diffuse, 0, 2000),
                Ambient = Read(ambient, -100, 85)
            };
            ApplySky(next);
        }, true));
    }

    TextBox SunAngle(string title, float angle, int limit)
    {
        var field = Number(title, angle);
        var slider = new Slider
        {
            Maximum = limit, Value = angle, TickFrequency = 1,
            IsSnapToTickEnabled = true, IsMoveToPointEnabled = true,
            ToolTip = title
        };
        slider.ValueChanged += (_, _) =>
        {
            if (!field.IsKeyboardFocusWithin)
                field.Text = slider.Value.ToString("0.#", CultureInfo.InvariantCulture);
        };
        field.TextChanged += (_, _) =>
        {
            if (field.IsKeyboardFocusWithin && float.TryParse(field.Text, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var value) && float.IsFinite(value))
                slider.Value = Math.Clamp(value, 0, limit);
        };
        Add(slider);
        return field;
    }

    void SunClock(Sky sky, Action<Sky> readout)
    {
        Label("Local date & time");
        var owner = project;
        var date = new DatePicker { SelectedDate = sky.Time.Date, MinHeight = 29 };
        var clock = Input(sky.Time.ToString("HH:mm", CultureInfo.InvariantCulture));
        clock.ToolTip = "24-hour time, e.g. 09:00 or 1300. Press Enter to apply.";
        clock.MaxLength = 5;
        clock.Width = 73;
        var fields = new DockPanel();
        DockIn(fields, clock, Dock.Right);
        fields.Children.Add(date);
        Add(fields);

        var slider = new Slider
        {
            Maximum = 1439, Value = Math.Floor(sky.Time.TimeOfDay.TotalMinutes),
            TickFrequency = 1, SmallChange = 1, LargeChange = 60, IsSnapToTickEnabled = true,
            ToolTip = "Drag to preview local time. Release to apply.", Margin = new(1, 6, 1, 4)
        };
        Add(slider);
        var presets = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
        Add(presets);
        var ambient = Number("Air temperature (°C)", sky.Ambient);
        DateTime Day() => date.SelectedDate?.Date ?? throw new InvalidOperationException("Choose a local date.");
        Sky Temperature(Sky next) => next with { Ambient = Read(ambient, -100, 85) };
        Sky AtTime(TimeOnly time) => Temperature(sky.AtLocal(Day() + time.ToTimeSpan()));
        void ApplyInput()
        {
            if (!Sky.TryClock(clock.Text, out var time))
                throw new InvalidOperationException("Enter a 24-hour time such as 9:00, 13:00 or 1700.");
            ApplySky(AtTime(time));
        }

        foreach (int hour in new[] { 9, 13, 15, 16, 17, 18 })
            presets.Children.Add(Btn($"{hour:00}:00", () => ApplySky(AtTime(new(hour, 0)))));
        Row(Btn("Now", () => ApplySky(Temperature(sky.AtUtc(DateTime.UtcNow)))),
            Btn("Apply time", ApplyInput, true));
        Hint("Drag the slider to preview shadows. Times use the selected location. Clear sky excludes clouds.");

        // Only the renderer sees this view during a drag. Saving, undo and the
        // production estimates continue to use the last committed project.
        SunPreview? frame = null;
        string? error = null;
        bool tracking = false, resetting = false;
        bool Current() => project == owner && ReferenceEquals(project.Sun, sky) && slider.IsLoaded;
        void Clear()
        {
            if (frame == null) return;
            if (ReferenceEquals(frame, sunPreview))
            {
                sunPreview = null;
                QueueDraw();
            }
            frame = null;
        }
        void Finish(bool commit)
        {
            var next = frame?.Display.Sun;
            Clear();
            if (!Current()) return;
            if (commit && next != null) ApplySky(next);
            else
            {
                if (commit && error != null) Notice(error);
                clock.Text = sky.Time.ToString("HH:mm", CultureInfo.InvariantCulture);
                resetting = true;
                slider.Value = Math.Floor(sky.Time.TimeOfDay.TotalMinutes);
                resetting = false;
                readout(sky);
            }
            error = null;
        }
        void Preview()
        {
            if (!Current()) return;
            var time = TimeOnly.MinValue.AddMinutes(slider.Value);
            clock.Text = time.ToString("HH:mm", CultureInfo.InvariantCulture);
            try
            {
                var next = AtTime(time);
                var view = new Project { Sun = next, Camera = SunCamera(next) };
                frame = sunPreview = new(owner, sky, view);
                error = null;
                readout(next);
                QueueDraw();
            }
            catch (InvalidOperationException ex)
            {
                Clear();
                readout(sky);
                if (error != ex.Message) Notice(ex.Message);
                error = ex.Message;
            }
        }
        void Scrub(MouseEventArgs e)
        {
            var track = slider.Template.FindName("PART_Track", slider) as System.Windows.Controls.Primitives.Track;
            double value = track != null ? track.ValueFromPoint(e.GetPosition(track))
                : slider.Maximum * e.GetPosition(slider).X / Math.Max(1, slider.ActualWidth);
            if (!double.IsFinite(value)) return;
            slider.Value = Math.Clamp(Math.Round(value), 0, slider.Maximum);
            if (frame == null) Preview();
        }
        slider.ValueChanged += (_, _) =>
        {
            if (!resetting && (tracking || slider.IsKeyboardFocused)) Preview();
        };
        slider.PreviewMouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            slider.Focus();
            tracking = slider.CaptureMouse();
            if (tracking) Scrub(e);
        };
        slider.PreviewMouseMove += (_, e) =>
        {
            if (tracking && e.LeftButton == MouseButtonState.Pressed) Scrub(e);
        };
        slider.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (!tracking) return;
            e.Handled = true;
            Scrub(e);
            tracking = false;
            slider.ReleaseMouseCapture();
            Finish(true);
        };
        slider.LostMouseCapture += (_, _) =>
        {
            if (!tracking) return;
            tracking = false;
            Finish(false);
        };
        slider.PreviewKeyUp += (_, e) =>
        {
            if (!tracking && e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown)
                Finish(true);
        };
        slider.LostKeyboardFocus += (_, _) => { if (!tracking && frame != null) Finish(false); };
        slider.Unloaded += (_, _) => Clear();
        clock.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Attempt(ApplyInput);
        };
        clock.TextChanged += (_, _) =>
        {
            if (clock.IsKeyboardFocusWithin && Sky.TryClock(clock.Text, out var time))
                slider.Value = time.ToTimeSpan().TotalMinutes;
        };
    }

    void SunWeather(Sky sky)
    {
        var owner = project;
        var title = sky.WeatherTime is null ? "Fetch current weather" : "Refresh weather";
        var fetch = Btn(title, () => { }, true);
        fetch.Click += async (_, _) =>
        {
            fetch.IsEnabled = false;
            fetch.Content = "Fetching weather…";
            bool Current() => fetch.IsLoaded && owner == project && project.Sun == sky;
            try
            {
                var next = await Solar.Weather(sky);
                if (Current()) ApplySky(next);
            }
            catch (Exception)
            {
                if (Current()) Notice("Weather unavailable. Check the connection and retry or use clear sky.");
            }
            finally
            {
                fetch.Content = title;
                fetch.IsEnabled = true;
            }
        };
        Add(fetch);
        Hint("Open-Meteo model snapshot • CC BY 4.0. Refresh for updated irradiance and air temperature.");
    }

    void SunLocation(Sky sky)
    {
        Label("Change location");
        var owner = project;
        var query = Input("");
        query.ToolTip = "City or town";
        var results = new StackPanel();
        var search = Btn("Find", () => { });
        search.Width = 72;
        var fields = new DockPanel();
        DockPanel.SetDock(search, Dock.Right);
        fields.Children.Add(search);
        fields.Children.Add(query);
        Add(fields);
        Add(results);

        async void Find()
        {
            string name = query.Text.Trim();
            if (name.Length < 2)
            {
                Notice("Enter at least two letters of a city or town.");
                return;
            }
            if (!search.IsEnabled) return;
            results.Children.Clear();
            search.Content = "…";
            search.IsEnabled = false;
            bool Current() => search.IsLoaded && owner == project && project.Sun == sky && query.Text.Trim() == name;
            try
            {
                var places = await Solar.Find(name);
                if (!Current()) return;
                if (places.Count == 0)
                {
                    Notice("No places found. Try a nearby town or enter coordinates.");
                    return;
                }
                var names = places.Select(p => p.Name).Prepend("Choose a place…").ToArray();
                var list = Choice(names, 0, index =>
                {
                    if (index <= 0 || !Current()) return;
                    var place = places[index - 1];
                    var next = sky with
                    {
                        Place = place.Name, Latitude = place.Lat, Longitude = place.Lon,
                        Zone = place.Zone, Offset = place.Offset(sky.Time), Local = sky.Time, WeatherTime = null, WeatherOffset = null
                    };
                    ApplySky(next);
                });
                results.Children.Add(list);
                list.IsDropDownOpen = true;
            }
            catch (Exception)
            {
                if (Current()) Notice("Place search unavailable. Retry or enter coordinates below.");
            }
            finally
            {
                search.Content = "Find";
                search.IsEnabled = true;
            }
        }
        search.Click += (_, _) => Find();
        query.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Find();
        };
        query.TextChanged += (_, _) => results.Children.Clear();
        Hint("City search by Open-Meteo and GeoNames. You can also enter coordinates directly.");

        var lat = Number("Latitude (° north)", sky.Latitude);
        var lon = Number("Longitude (° east)", sky.Longitude);
        var offset = Number("UTC offset (hours)", sky.Offset);
        Add(Btn("Use coordinates", () =>
        {
            float latitude = Read(lat, -90, 90);
            float longitude = Read(lon, -180, 180);
            var next = sky with
            {
                Place = $"{latitude:0.####}°, {longitude:0.####}°",
                Latitude = latitude, Longitude = longitude,
                Zone = "", Offset = Read(offset, -12, 14), Local = sky.Time, WeatherTime = null, WeatherOffset = null
            };
            ApplySky(next);
        }));
        Hint("Use negative values for south and west. Coordinates use a fixed offset in clear-sky mode. Weather sets its own local time.");
    }
}
