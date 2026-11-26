using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal static class AnimationUtil
    {
        internal static int MouthFor(char letter, int step)
        {
            char lower = char.ToLowerInvariant(letter);
            if ("aeo".IndexOf(lower) >= 0) return char.IsUpper(letter) ? 4 : 3;
            if ("iuy".IndexOf(lower) >= 0) return 2;
            if ("mbp".IndexOf(lower) >= 0 || !char.IsLetter(letter)) return 0;
            return step % 2 == 1 ? 1 : 2;
        }

        private static GraphicsPath[] noteShapes;
        private static readonly ImageAttributes NodEdges = Mirrored();

        private static ImageAttributes Mirrored()
        {
            ImageAttributes edges = new ImageAttributes();
            edges.SetWrapMode(WrapMode.TileFlipXY);
            return edges;
        }

        internal static GraphicsPath[] NoteShapes()
        {
            if (noteShapes != null) return noteShapes;
            string[] marks = { "\u266A", "\u266B", "\u266C" };
            GraphicsPath[] made = new GraphicsPath[marks.Length];
            FontFamily family;
            try { family = new FontFamily("Segoe UI Symbol"); }
            catch (ArgumentException) { family = new FontFamily(System.Drawing.Text.GenericFontFamilies.SansSerif); }
            using (family)
                for (int i = 0; i < marks.Length; i++)
                {
                    GraphicsPath path = new GraphicsPath();
                    path.AddString(marks[i], family, (int)FontStyle.Bold, 100, PointF.Empty, StringFormat.GenericTypographic);
                    RectangleF bounds = path.GetBounds();
                    using (Matrix centre = new Matrix())
                    {
                        float fit = 1 / Math.Max(1, bounds.Height);
                        centre.Scale(fit, fit);
                        centre.Translate(-(bounds.Left + bounds.Width / 2), -(bounds.Top + bounds.Height / 2));
                        path.Transform(centre);
                    }
                    made[i] = path;
                }
            noteShapes = made;
            return made;
        }

        internal static void Nod(Graphics graphics, Bitmap strip, int cell, int width, float wide, float tall, float nod, bool sitting)
        {
            int high = strip.Height;
            float head = sitting ? 196 : 138, chest = sitting ? 232 : 176, neck = sitting ? 214 : 152;
            float scale = tall / high, left = cell * width, drop = nod * 10, lean = nod * 0.22f;
            Func<float, float, PointF> at = delegate(float x, float y)
            {
                float w = y <= head ? 1 : y >= chest ? 0 : (chest - y) / (chest - head);
                w = w * w * (3 - 2 * w);
                return new PointF((x + (neck - y) * lean * w) * scale - wide / 2f, (y + drop * w) * scale - tall / 2f);
            };
            Action<float, float> piece = delegate(float top, float bottom)
            {
                graphics.DrawImage(strip, new[] { at(0, top), at(width, top), at(0, bottom) }, new RectangleF(left, top, width, bottom - top), GraphicsUnit.Pixel, NodEdges);
            };
            piece(chest, high);
            for (float y = chest; y > head; y -= 3) piece(Math.Max(head, y - 3), y + 1);
            piece(0, head + 1);
        }

        internal static int WalkTarget(int at, int from, int to, int size, double side, double length)
        {
            int shortest = size / 2;
            int longest = size * 3;
            bool right = side < 0.5;
            if ((right ? to - at : at - from) < shortest) right = !right;
            int room = Math.Min(longest, right ? to - at : at - from);
            if (room < shortest) return at;
            int step = shortest + (int)((room - shortest) * length);
            return right ? at + step : at - step;
        }
    }
}
