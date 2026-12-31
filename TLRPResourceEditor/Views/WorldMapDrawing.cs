using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TLRPResourceEditor.Data;
using TLRPResourceEditor.Models;
using TLRPResourceEditor.ViewModels;

namespace TLRPResourceEditor.Views
{
    /// <summary>
    /// An area on the game's own minimap: the game's monsters (red, orange when changed, ring when rare), added monsters (blue)
    /// and the points where a monster can be added (small dots). Wheel = zoom, drag = move, click = choose.
    /// </summary>
    public class WorldMapDrawing : FrameworkElement
    {
        private static readonly Brush Back = Frozen(0, 0, 0), PathBrush = Frozen(0x8F, 0xA9, 0xB5), GameBrush = Frozen(0xFF, 0x5A, 0x5F),
            ChangedBrush = Frozen(0xFF, 0xB0, 0x3B), AddedBrush = Frozen(0x4D, 0xA3, 0xFF), PickedBrush = Frozen(0x5C, 0xE0, 0x8A), LabelBack = Frozen(0x05, 0x0A, 0x10);
        private WorldMapViewModel model;
        private BitmapSource picture;
        private double scale, centerU, centerV; // u runs right (world Y), v runs down (minus world X)
        private bool fitted;
        private Point pressed, last, mouse;
        private bool isDown, isDragging, isOver;

        private static Brush Frozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public WorldMapDrawing()
        {
            ClipToBounds = true;
            Cursor = Cursors.Hand;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            DataContextChanged += (s, e) =>
            {
                if (model != null) { model.DrawingChanged -= InvalidateVisual; model.AreaChanged -= NewArea; }
                model = DataContext as WorldMapViewModel;
                if (model != null) { model.DrawingChanged += InvalidateVisual; model.AreaChanged += NewArea; }
                NewArea();
            };
        }

        private void NewArea()
        {
            var p = model?.Picture;
            picture = p == null ? null : BitmapSource.Create(p.Width, p.Height, 96, 96, PixelFormats.Bgra32, null, p.Pixels, p.Width * 4);
            fitted = false;
            InvalidateVisual();
        }

        /// <summary>Shows the whole area.</summary>
        public void Fit()
        {
            fitted = false;
            InvalidateVisual();
        }

        private void FitNow()
        {
            var all = model.PathPoints.Concat(model.Markers.Values).ToList();
            if (all.Count == 0) return;
            double u0 = all.Min(p => p.Y), u1 = all.Max(p => p.Y), v0 = all.Min(p => -p.X), v1 = all.Max(p => -p.X);
            scale = Math.Min((ActualWidth - 50) / Math.Max(600, u1 - u0), (ActualHeight - 50) / Math.Max(600, v1 - v0));
            centerU = (u0 + u1) / 2;
            centerV = (v0 + v1) / 2;
            fitted = true;
        }

        private Point ToScreen(double u, double v) => new Point(ActualWidth / 2 + (u - centerU) * scale, ActualHeight / 2 + (v - centerV) * scale);
        private Point ToScreen(Spot p) => ToScreen(p.Y, -p.X);

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Back, null, new Rect(0, 0, ActualWidth, ActualHeight));
            if (model == null || ActualWidth < 60 || ActualHeight < 60) return;
            if (!fitted) FitNow();
            if (!fitted) return;

            if (picture != null)
            {
                var m = model.Picture;
                dc.DrawImage(picture, new Rect(ToScreen(m.WorldY, -m.WorldX), ToScreen(m.WorldY + m.WorldWidth, -m.WorldX + m.WorldHeight)));
            }
            foreach (var p in model.PathPoints) Dot(dc, p, PathBrush, 1.8);
            foreach (var m in model.Markers)
            {
                var brush = model.IsChanged(m.Key) ? ChangedBrush : GameBrush;
                Dot(dc, m.Value, brush, 5);
                if (model.IsRare(m.Key)) dc.DrawEllipse(null, new Pen(brush, 1.5), ToScreen(m.Value), 8, 8);
                if (m.Key == model.SelectedMarker) Ring(dc, m.Value);
            }
            foreach (var a in model.Added)
            {
                Dot(dc, a.Place, AddedBrush, 6);
                if (a == model.Selected) Ring(dc, a.Place);
            }
            if (model.Spot.HasValue) Ring(dc, model.Spot.Value);
            if (isOver && !isDragging) DrawHover(dc);
        }

        private void Dot(DrawingContext dc, Spot p, Brush brush, double size) => dc.DrawEllipse(brush, null, ToScreen(p), size, size);
        private void Ring(DrawingContext dc, Spot p) => dc.DrawEllipse(null, new Pen(PickedBrush, 3), ToScreen(p), 11, 11);

        private void DrawHover(DrawingContext dc)
        {
            AddedMonster added;
            int marker;
            Spot? point;
            Under(mouse, out added, out marker, out point);
            var text = added != null ? added.Monster.Name + " (added)" : marker >= 0 ? model.NamesAt(marker) : point.HasValue ? "add a monster here" : null;
            if (text == null) return;
            var at = added != null ? ToScreen(added.Place) : marker >= 0 ? ToScreen(model.Markers[marker]) : ToScreen(point.Value);
            dc.DrawEllipse(null, new Pen(Brushes.White, 1.5), at, 9, 9);
            var label = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 13, Brushes.White);
            var x = Math.Max(4, Math.Min(at.X + 14, ActualWidth - label.Width - 16));
            var y = Math.Max(4, at.Y - 32);
            dc.DrawRoundedRectangle(LabelBack, new Pen(PathBrush, 1), new Rect(x, y, label.Width + 12, label.Height + 6), 3, 3);
            dc.DrawText(label, new Point(x + 6, y + 3));

            // the faces of these monsters
            var looks = added != null ? new List<int> { added.Look } : marker >= 0 ? model.LooksAt(marker) : new List<int>();
            var faces = looks.Select(GameImage.FaceOf).Where(f => f != null).ToList();
            if (faces.Count == 0) return;
            const double w = 128, h = 24;
            var top = y + label.Height + 8;
            if (top + faces.Count * h + 8 > ActualHeight) top = y - faces.Count * h - 10;
            x = Math.Min(x, ActualWidth - w - 14);
            dc.DrawRoundedRectangle(LabelBack, new Pen(PathBrush, 1), new Rect(x, top, w + 10, faces.Count * h + 8), 3, 3);
            for (var i = 0; i < faces.Count; i++) dc.DrawImage(faces[i], new Rect(x + 5, top + 4 + i * h, w, h));
        }

        /// <summary>What lies under a point of the screen. Monsters win over empty places.</summary>
        private void Under(Point at, out AddedMonster added, out int marker, out Spot? point)
        {
            added = null;
            marker = -1;
            point = null;
            var best = 13.0 * 13;
            foreach (var a in model.Added)
            {
                var d = (ToScreen(a.Place) - at).LengthSquared;
                if (d < best) { best = d; added = a; }
            }
            foreach (var m in model.Markers)
            {
                var d = (ToScreen(m.Value) - at).LengthSquared;
                if (d < best) { best = d; marker = m.Key; added = null; }
            }
            if (added != null || marker >= 0) return;
            foreach (var p in model.PathPoints)
            {
                var d = (ToScreen(p) - at).LengthSquared;
                if (d < best) { best = d; point = p; }
            }
        }

        // ---- mouse ----
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (model == null || !fitted) return;
            isDown = true;
            isDragging = false;
            pressed = last = e.GetPosition(this);
            CaptureMouse();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            mouse = e.GetPosition(this);
            isOver = model != null && fitted;
            if (isDown && (isDragging || (mouse - pressed).LengthSquared > 25))
            {
                isDragging = true;
                centerU -= (mouse.X - last.X) / scale;
                centerV -= (mouse.Y - last.Y) / scale;
                last = mouse;
            }
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!isDown) return;
            isDown = false;
            ReleaseMouseCapture();
            var click = !isDragging;
            isDragging = false;
            if (!click) return;
            AddedMonster added;
            int marker;
            Spot? point;
            Under(e.GetPosition(this), out added, out marker, out point);
            if (added != null) model.PickAdded(added);
            else if (marker >= 0) model.PickMarker(marker);
            else if (point.HasValue) model.Pick(point.Value);
            else model.PickNothing();
            e.Handled = true;
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            isOver = false;
            InvalidateVisual();
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            if (model == null || !fitted) return;
            var at = e.GetPosition(this);
            double u = centerU + (at.X - ActualWidth / 2) / scale, v = centerV + (at.Y - ActualHeight / 2) / scale;
            scale = Math.Max(0.002, Math.Min(1, scale * Math.Pow(1.25, e.Delta / 120.0)));
            centerU = u - (at.X - ActualWidth / 2) / scale;
            centerV = v - (at.Y - ActualHeight / 2) / scale;
            InvalidateVisual();
            e.Handled = true;
        }
    }
}
