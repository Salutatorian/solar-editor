using System.Windows;
using System.Windows.Controls;

namespace SolarEditor;

partial class Studio
{
    void CarportSettings(Roof r)
    {
        var frame = r.Frame ?? new Carport();
        var face = r.Faces().First();
        var bays = frame.Bays(r.Width);
        Label("Carport frame");
        Hint($"{bays.Count} bays × {bays.Step:0.##} m   ·   {bays.Count * (frame.DoubleStalls ? 2 : 1)} stalls");
        var layout = Choice(["Centre T", "Centre Y", "Edge posts"], (int)frame.Layout);
        var stalls = Choice(["Single stall", "Double stall"], frame.DoubleStalls ? 1 : 0);
        Row(layout, stalls);
        var width = Number("Max stall width (m)", frame.StallWidth);
        var left = Number("Left setback (m)", Math.Min(frame.LeftInset, r.Width * .45f));
        var right = Number("Right setback (m)", Math.Min(frame.RightInset, r.Width * .45f));
        float limit = face.H * .45f;
        var offset = Number("Row offset (m)", Math.Clamp(frame.RowOffset, -limit, limit));
        var edge = Number("Edge setback (m)", Math.Min(frame.EdgeInset, limit));
        void UpdateLayoutFields()
        {
            edge.IsEnabled = layout.SelectedIndex == (int)ColumnLayout.Edges;
            offset.IsEnabled = !edge.IsEnabled;
        }
        UpdateLayoutFields();
        layout.SelectionChanged += (_, _) => UpdateLayoutFields();
        var post = Number("Square post (mm)", frame.PostWidth * 1000);
        var flange = Number("I-beam width (mm)", frame.BeamWidth * 1000);
        var depth = Number("I-beam depth (mm)", frame.BeamDepth * 1000);
        var height = Number("Purlin depth (mm)", frame.PurlinDepth * 1000);
        var pitch = Number("Max rail pitch (m)", frame.PurlinPitch);

        void Commit(ExtraBeam[]? beams)
        {
            var updated = new Carport((ColumnLayout)layout.SelectedIndex, stalls.SelectedIndex == 1,
                Read(width, .5f, 30), Read(left, 0, r.Width * .45f), Read(right, 0, r.Width * .45f),
                Read(offset, -limit, limit), Read(edge, 0, limit), Read(post, 40, 1500) / 1000,
                Read(flange, 25, 1500) / 1000, Read(depth, 30, 2500) / 1000,
                Read(height, 25, 1000) / 1000, Read(pitch, .12f, 20), beams);
            Edit(() =>
            {
                int index = project.Roofs.FindIndex(item => item.Id == r.Id);
                project.Roofs[index] = project.Roofs[index] with { Frame = updated };
            });
        }
        Add(Btn("Apply frame", () => Commit(frame.Beams), true));

        var extra = frame.Beams ?? [];
        var panel = new StackPanel();
        var fold = new Expander { Header = $"Individual beams ({extra.Length})", Content = panel, Margin = new Thickness(0, 5, 0, 3) };
        Add(fold);
        var picker = Choice(["New beam", .. extra.Select((b, i) => $"{i + 1}   {(b.DownSlope ? "Slope" : "Across")}   ·   {b.Length:0.##} m")], 0);
        panel.Children.Add(picker);
        panel.Children.Add(Text("Offsets from centre, positive right and downhill.", 11));
        var direction = Choice(["Across bays", "Down slope"], 0);
        panel.Children.Add(direction);
        TextBox Field(string name)
        {
            var field = Input("");
            field.Tag = name;
            field.Width = 86;
            var line = new DockPanel();
            DockIn(line, field, Dock.Right);
            line.Children.Add(Text(name, 12.5));
            panel.Children.Add(line);
            return field;
        }
        var x = Field("Right (m)");
        var y = Field("Down slope (m)");
        var z = Field("Top drop (m)");
        var length = Field("Length (m)");
        var w = Field("Width (mm)");
        var h = Field("Depth (mm)");
        ExtraBeam ReadBeam() => new(direction.SelectedIndex == 1, Read(x, -500, 500), Read(y, -3000, 3000),
            Read(z, -10, 150), Read(length, .05f, 3000), Read(w, 15, 1500) / 1000, Read(h, 20, 2500) / 1000);
        var save = Btn("Add beam", () =>
        {
            var list = extra.ToList();
            if (picker.SelectedIndex == 0) list.Add(ReadBeam());
            else list[picker.SelectedIndex - 1] = ReadBeam();
            Commit(list.ToArray());
        }, true);
        var remove = Btn("Remove beam", () => Commit(extra.Where((_, i) => i != picker.SelectedIndex - 1).ToArray()));
        panel.Children.Add(save);
        panel.Children.Add(remove);
        void Pick()
        {
            int index = picker.SelectedIndex - 1;
            var b = index < 0 ? new ExtraBeam(false, 0, 0, 0, face.W, .09f, frame.PurlinDepth) : extra[index];
            direction.SelectedIndex = b.DownSlope ? 1 : 0;
            x.Text = b.X.ToString();
            y.Text = b.Y.ToString();
            z.Text = b.Drop.ToString();
            length.Text = b.Length.ToString();
            w.Text = (b.Width * 1000).ToString("0.###");
            h.Text = (b.Depth * 1000).ToString("0.###");
            save.Content = index < 0 ? "Add beam" : "Update beam";
            remove.Visibility = index < 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        Pick();
        picker.SelectionChanged += (_, _) => Pick();
        direction.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedIndex != 0) return;
            length.Text = (direction.SelectedIndex == 1 ? face.H : face.W).ToString("0.#####");
            z.Text = (direction.SelectedIndex == 1 ? frame.PurlinDepth : 0).ToString("0.#####");
        };
    }
}
