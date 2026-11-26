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
        /// <summary>
        /// Returns the mouth cell index for a given letter and animation step.
        /// </summary>
        /// <param name="letter">The letter to animate.</param>
        /// <param name="step">The animation step (0-based).</param>
        /// <returns>The mouth cell index (0 = closed, 1 = small, 2 = medium, 3 = open, 4 = wide).</returns>
        internal static int MouthFor(char letter, int step)
        {
            char lower = char.ToLowerInvariant(letter);
            if ("aeo".IndexOf(lower) >= 0) return char.IsUpper(letter) ? 4 : 3;
            if ("iuy".IndexOf(lower) >= 0) return 2;
            if ("mbp".IndexOf(lower) >= 0 || !char.IsLetter(letter)) return 0;
            return step % 2 == 1 ? 1 : 2;
        }

        private static GraphicsPath[]? noteShapes;
        private static readonly ImageAttributes NodEdges = Mirrored();

        private static ImageAttributes Mirrored()
        {
            ImageAttributes edges = new ImageAttributes();
            edges.SetWrapMode(WrapMode.TileFlipXY);
            return edges;
        }

        /// <summary>
        /// Builds the graphics paths for music note shapes (eighth, quarter, sixteenth notes).
        /// </summary>
        /// <returns>An array of GraphicsPath objects, one per note shape, cached after first creation.</returns>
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

        /// <summary>
        /// Draws a nodding animation frame for the character's head using affine transformation.
        /// </summary>
        /// <param name="graphics">The graphics context to draw on.</param>
        /// <param name="strip">The animation strip bitmap.</param>
        /// <param name="cell">The current animation cell index.</param>
        /// <param name="width">The width of a single cell in the strip.</param>
        /// <param name="wide">The scaled width of the character.</param>
        /// <param name="tall">The scaled height of the character.</param>
        /// <param name="nod">The nod intensity (0 = no nod, 1 = full nod).</param>
        /// <param name="sitting">Whether the character is sitting (affects head position).</param>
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

        /// <summary>
        /// Calculates a walk target position within a given range.
        /// </summary>
        /// <param name="at">Current X position.</param>
        /// <param name="from">Minimum allowed X position.</param>
        /// <param name="to">Maximum allowed X position.</param>
        /// <param name="size">Character size for scale (determines shortest/longest step).</param>
        /// <param name="side">Direction bias (0 = right, 1 = left).</param>
        /// <param name="length">Step length fraction (0 = shortest, 1 = longest).</param>
        /// <returns>The target X position, or <paramref name="at"/> if no valid target exists.</returns>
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
