using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TLRPResourceEditor.Models;
using TLRPResourceEditor.ViewModels;

namespace TLRPResourceEditor.Views
{
    /// <summary>Shared colors and text for the drawings.</summary>
    internal static class Ink
    {
        public static readonly Brush Text = Of(0x33, 0x41, 0x4E), Soft = Of(0x6B, 0x77, 0x85), Line = Of(0xE1, 0xE7, 0xED), Teal = Of(0x12, 0x83, 0x9A),
            Pale = Of(0xD3, 0xEE, 0xF2), Amber = Of(0xF2, 0xA9, 0x3B), Red = Of(0xD0, 0x40, 0x40);

        public static Brush Of(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public static FormattedText Write(string text, double size, Brush brush, bool bold = false) =>
            new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, brush);
    }

    /// <summary>Which battle rank an enemy has at which battle rank of the player.</summary>
    public class BrChart : FrameworkElement
    {
        public static readonly DependencyProperty UnitProperty = DependencyProperty.Register("Unit", typeof(MonsterFormation), typeof(BrChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((BrChart)d).UnitChanged(e.OldValue, e.NewValue)));

        public MonsterFormation Unit
        {
            get { return (MonsterFormation)GetValue(UnitProperty); }
            set { SetValue(UnitProperty, value); }
        }

        private void UnitChanged(object old, object now)
        {
            var a = old as INotifyPropertyChanged;
            if (a != null) a.PropertyChanged -= Redraw;
            var b = now as INotifyPropertyChanged;
            if (b != null) b.PropertyChanged += Redraw;
        }

        private void Redraw(object sender, PropertyChangedEventArgs e) => InvalidateVisual();

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
            var u = Unit;
            const double left = 46, bottom = 40, top = 12, right = 14;
            double w = ActualWidth - left - right, h = ActualHeight - top - bottom;
            if (w < 50 || h < 50) return;

            var bands = new List<int[]>(); // from player BR, min, max
            if (u != null)
            {
                bands.Add(new[] { 0, u.BRMin1, u.BRMax1 });
                if (!u.LinkedBR)
                {
                    if (u.BR2PlayerBR > 0) bands.Add(new[] { u.BR2PlayerBR, u.BRMin2, u.BRMax2 });
                    if (u.BR3PlayerBR > u.BR2PlayerBR) bands.Add(new[] { u.BR3PlayerBR, u.BRMin3, u.BRMax3 });
                }
            }
            var limit = Math.Max(100, bands.Count == 0 ? 0 : bands.Max(b => Math.Max(b[2], b[0] + 10)));
            limit = (limit + 19) / 20 * 20;
            Func<double, double> x = v => left + w * v / limit, y = v => top + h * (1 - v / limit);

            var grid = new Pen(Ink.Line, 1);
            for (var v = 0; v <= limit; v += limit > 160 ? 40 : 20)
            {
                dc.DrawLine(grid, new Point(left, y(v)), new Point(left + w, y(v)));
                dc.DrawLine(grid, new Point(x(v), top), new Point(x(v), top + h));
                var t = Ink.Write(v.ToString(), 11, Ink.Soft);
                dc.DrawText(t, new Point(left - t.Width - 6, y(v) - t.Height / 2));
                dc.DrawText(t, new Point(x(v) - t.Width / 2, top + h + 4));
            }
            var same = new Pen(Ink.Soft, 1) { DashStyle = DashStyles.Dash };
            dc.DrawLine(same, new Point(x(0), y(0)), new Point(x(limit), y(limit)));
            for (var i = 0; i < bands.Count; i++)
            {
                double x0 = x(bands[i][0]), x1 = x(i + 1 < bands.Count ? bands[i + 1][0] : limit);
                int lo = Math.Min(bands[i][1], bands[i][2]), hi = Math.Max(bands[i][1], bands[i][2]);
                var r = new Rect(x0, y(hi), Math.Max(2, x1 - x0), Math.Max(3, y(lo) - y(hi)));
                dc.DrawRectangle(Ink.Pale, new Pen(Ink.Teal, 1.5), r);
                var t = Ink.Write(lo == hi ? $"BR {lo}" : $"BR {lo} to {hi}", 12, Ink.Teal, true);
                if (t.Width > r.Width) t = Ink.Write(lo == hi ? $"{lo}" : $"{lo}-{hi}", 11, Ink.Teal, true);
                dc.DrawText(t, new Point(r.X + (r.Width - t.Width) / 2, Math.Max(top, r.Y - t.Height - 2)));
            }
            if (u != null && u.BRMaxLevel > 0 && u.BRMaxLevel <= limit)
            {
                dc.DrawLine(new Pen(Ink.Red, 1.5), new Point(left, y(u.BRMaxLevel)), new Point(left + w, y(u.BRMaxLevel)));
                var t = Ink.Write("max BR " + u.BRMaxLevel, 11, Ink.Red);
                dc.DrawText(t, new Point(left + 6, Math.Max(top, y(u.BRMaxLevel) - t.Height - 1)));
            }
            var a = Ink.Write("Your battle rank", 12, Ink.Text);
            dc.DrawText(a, new Point(left + (w - a.Width) / 2, top + h + 20));
            a = Ink.Write("Enemy battle rank", 12, Ink.Text);
            dc.PushTransform(new RotateTransform(-90, 8, top + h / 2));
            dc.DrawText(a, new Point(8 - a.Width / 2, top + h / 2 - a.Height / 2));
            dc.Pop();
        }
    }

    /// <summary>All tiers and versions of an art side by side. Click one to edit it.</summary>
    public class ArtFamily : FrameworkElement
    {
        private static readonly string[] Tiers = { "I", "II", "III", "IV", "V" };
        private static readonly KeyValuePair<int, string>[] Versions =
        {
            new KeyValuePair<int, string>(0, "Normal"), new KeyValuePair<int, string>(-1, "Nimble"), new KeyValuePair<int, string>(-2, "Swift"),
            new KeyValuePair<int, string>(1, "Mighty"), new KeyValuePair<int, string>(2, "Peerless"),
        };
        private const double Left = 70, Top = 20;
        private ArtStatsViewModel model;
        private List<BattleArt> family = new List<BattleArt>();
        private List<KeyValuePair<int, string>> rows = new List<KeyValuePair<int, string>>();

        public ArtFamily()
        {
            Cursor = Cursors.Hand;
            DataContextChanged += (s, e) =>
            {
                if (model != null) model.PropertyChanged -= ModelChanged;
                model = DataContext as ArtStatsViewModel;
                if (model != null) model.PropertyChanged += ModelChanged;
                Collect();
            };
        }

        private void ModelChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "Selected") Collect();
        }

        private void Collect()
        {
            foreach (var a in family) a.PropertyChanged -= ArtChanged;
            family = model?.Selected == null ? new List<BattleArt>() : BattleArt.All.Where(model.Selected.IsSameArt).Where(a => a.Tier >= 1 && a.Tier <= 5).ToList();
            foreach (var a in family) a.PropertyChanged += ArtChanged;
            rows = Versions.Where(v => family.Any(a => a.Version == v.Key)).ToList();
            InvalidateVisual();
        }

        private void ArtChanged(object sender, PropertyChangedEventArgs e) => InvalidateVisual();

        private Rect Cell(int row, int column)
        {
            double w = (ActualWidth - Left) / 5, h = (ActualHeight - Top) / Math.Max(rows.Count, 3);
            return new Rect(Left + column * w + 2, Top + row * h + 2, Math.Max(1, w - 4), Math.Max(1, h - 4));
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
            if (ActualWidth < 200 || ActualHeight < 60) return;
            if (family.Count < 2)
            {
                dc.DrawText(Ink.Write(model?.Selected == null ? "Choose an art on the left." : "This art has only one version.", 12, Ink.Soft), new Point(0, 4));
                return;
            }
            var strongest = Math.Max(1, family.Max(a => a.Power));
            for (var c = 0; c < 5; c++)
            {
                var t = Ink.Write("Tier " + Tiers[c], 11, Ink.Soft);
                dc.DrawText(t, new Point(Cell(0, c).X + 4, 1));
            }
            for (var r = 0; r < rows.Count; r++)
            {
                var t = Ink.Write(rows[r].Value, 12, Ink.Text);
                dc.DrawText(t, new Point(0, Cell(r, 0).Y + (Cell(r, 0).Height - t.Height) / 2));
                for (var c = 0; c < 5; c++)
                {
                    var art = family.FirstOrDefault(a => a.Version == rows[r].Key && a.Tier == c + 1);
                    if (art == null) continue;
                    var cell = Cell(r, c);
                    dc.DrawRectangle(Ink.Line, null, cell);
                    dc.DrawRectangle(art.IsModified ? Ink.Amber : Ink.Pale, null, new Rect(cell.X, cell.Y, cell.Width * art.Power / strongest, cell.Height));
                    if (art == model.Selected) dc.DrawRectangle(null, new Pen(Ink.Teal, 2.5), cell);
                    var label = Ink.Write($"power {art.Power}", 11, Ink.Text, art == model.Selected);
                    dc.DrawText(label, new Point(cell.X + 5, cell.Y + (cell.Height - label.Height) / 2));
                    label = Ink.Write($"{art.Ap} AP", 11, Ink.Text);
                    dc.DrawText(label, new Point(cell.Right - label.Width - 5, cell.Y + (cell.Height - label.Height) / 2));
                }
            }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            var at = e.GetPosition(this);
            for (var r = 0; r < rows.Count; r++)
                for (var c = 0; c < 5; c++)
                {
                    if (!Cell(r, c).Contains(at)) continue;
                    var art = family.FirstOrDefault(a => a.Version == rows[r].Key && a.Tier == c + 1);
                    if (art != null) model.Selected = art;
                    return;
                }
        }
    }
}
