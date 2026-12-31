using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Views
{
    /// <summary>
    /// A small picture from the game. Set one of: Portrait or Face (a "look", see GamePictures), Item (table * 65536 + row), Equipment (row), Art (icon number).
    /// It takes no room if there is no picture.
    /// </summary>
    public class GameImage : Image
    {
        public static readonly DependencyProperty PortraitProperty = Number("Portrait"), FaceProperty = Number("Face"), ItemProperty = Number("Item"),
            EquipmentProperty = Number("Equipment"), ArtProperty = Number("Art");

        public int Portrait { get { return (int)GetValue(PortraitProperty); } set { SetValue(PortraitProperty, value); } }
        public int Face { get { return (int)GetValue(FaceProperty); } set { SetValue(FaceProperty, value); } }
        public int Item { get { return (int)GetValue(ItemProperty); } set { SetValue(ItemProperty, value); } }
        public int Equipment { get { return (int)GetValue(EquipmentProperty); } set { SetValue(EquipmentProperty, value); } }
        public int Art { get { return (int)GetValue(ArtProperty); } set { SetValue(ArtProperty, value); } }

        private static readonly Dictionary<GamePicture, BitmapSource> made = new Dictionary<GamePicture, BitmapSource>();

        public GameImage()
        {
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }

        private static DependencyProperty Number(string name) =>
            DependencyProperty.Register(name, typeof(int), typeof(GameImage), new PropertyMetadata(-1, (d, e) => ((GameImage)d).Show()));

        private void Show()
        {
            Source = Ready(Portrait >= 0 ? GamePictures.Portrait(Portrait) ?? GamePictures.Face(Portrait)
                : Face >= 0 ? GamePictures.Face(Face)
                : Item >= 0 ? GamePictures.Icon(GamePictures.IconOf(Item))
                : Equipment >= 0 ? GamePictures.Icon(GamePictures.IconOf(127 << 16 | Equipment))
                : Art >= 0 ? GamePictures.ArtIcon(Art) : null);
        }

        /// <summary>The narrow face for other drawings, or null.</summary>
        internal static BitmapSource FaceOf(int look) => Ready(GamePictures.Face(look));

        private static BitmapSource Ready(GamePicture p)
        {
            BitmapSource b = null;
            if (p != null && !made.TryGetValue(p, out b)) made[p] = b = Make(p);
            return b;
        }

        internal static BitmapSource Make(GamePicture p)
        {
            var b = BitmapSource.Create(p.Width, p.Height, 96, 96, PixelFormats.Bgra32, null, p.Pixels, 4 * p.Width);
            b.Freeze();
            return b;
        }
    }

    /// <summary>Shows the 3D model of a character or monster (Creature = look) or of a weapon or shield (Weapon = row of table 127). Drag to turn it.</summary>
    public class ModelView : FrameworkElement
    {
        public static readonly DependencyProperty CreatureProperty = Number("Creature"), WeaponProperty = Number("Weapon");

        public int Creature { get { return (int)GetValue(CreatureProperty); } set { SetValue(CreatureProperty, value); } }
        public int Weapon { get { return (int)GetValue(WeaponProperty); } set { SetValue(WeaponProperty, value); } }

        private BitmapSource picture;
        private bool busy, again, loading;
        private double turn, tilt;
        private Point? pressed;

        public ModelView()
        {
            Cursor = Cursors.SizeAll;
            ToolTip = "Drag to turn it. Double-click to put it back.";
            SizeChanged += (s, e) => Draw();
            IsVisibleChanged += (s, e) => Draw();
        }

        private static DependencyProperty Number(string name) =>
            DependencyProperty.Register(name, typeof(int), typeof(ModelView), new PropertyMetadata(-1, (d, e) => ((ModelView)d).Another()));

        private void Another()
        {
            picture = null;
            loading = true;
            Straight();
            Draw();
        }

        private void Straight()
        {
            var flat = Weapon >= 0 && !GamePictures.IsShield(Weapon);
            turn = flat ? 12 : Weapon >= 0 ? 20 : 28;
            tilt = 8;
        }

        /// <summary>Draws in the background, so that lists stay quick; only the last request counts.</summary>
        private async void Draw()
        {
            InvalidateVisual();
            if (!IsVisible || ActualWidth < 20 || ActualHeight < 20) return;
            if (busy)
            {
                again = true;
                return;
            }
            busy = true;
            try
            {
                do
                {
                    again = false;
                    int creature = Creature, weapon = Weapon, w = (int)ActualWidth, h = (int)ActualHeight;
                    double a = turn, b = tilt;
                    var p = await Task.Run(() =>
                    {
                        var model = weapon >= 0 ? GamePictures.Weapon(weapon) : GamePictures.Creature(creature);
                        return model == null ? null : model.Render(w, h, a, b, weapon >= 0 && !GamePictures.IsShield(weapon));
                    });
                    if (creature != Creature || weapon != Weapon) continue; // something else was picked meanwhile
                    loading = false;
                    picture = p == null ? null : GameImage.Make(p);
                    InvalidateVisual();
                } while (again);
            }
            catch (Exception)
            {
                loading = false;
                picture = null;
                InvalidateVisual();
            }
            finally
            {
                busy = false;
            }
        }

        protected override void OnRender(DrawingContext d)
        {
            if (Creature < 0 && !GamePictures.HasModel(Weapon)) return; // accessories have no model
            var all = new Rect(0, 0, ActualWidth, ActualHeight);
            d.DrawRoundedRectangle(Back, null, all, 4, 4);
            if (picture != null) d.DrawImage(picture, new Rect(0, 0, picture.PixelWidth, picture.PixelHeight));
            else
            {
                var t = Ink.Write(loading ? "Loading..." : "No picture", 11, Ink.Soft);
                d.DrawText(t, new Point((ActualWidth - t.Width) / 2, (ActualHeight - t.Height) / 2));
            }
        }

        private static readonly Brush Back = MakeBack();
        private static Brush MakeBack()
        {
            var b = new LinearGradientBrush(Color.FromRgb(0xF7, 0xFA, 0xFB), Color.FromRgb(0xD9, 0xE4, 0xE9), 90);
            b.Freeze();
            return b;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                Straight();
                Draw();
            }
            else
            {
                pressed = e.GetPosition(this);
                CaptureMouse();
            }
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (pressed == null) return;
            var at = e.GetPosition(this);
            turn += (at.X - pressed.Value.X) * 0.8;
            tilt = Math.Max(-60, Math.Min(80, tilt + (at.Y - pressed.Value.Y) * 0.6));
            pressed = at;
            Draw();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            pressed = null;
            ReleaseMouseCapture();
        }

        protected override void OnLostMouseCapture(MouseEventArgs e) => pressed = null;
    }
}
