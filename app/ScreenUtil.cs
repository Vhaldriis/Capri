using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace CapriDesktop
{
    internal static class ScreenUtil
    {
        internal static Bitmap LoadArt(string name)
        {
            using (Stream image = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (image == null) return null;
                using (Bitmap original = new Bitmap(image))
                {
                    Bitmap copy = new Bitmap(original.Width, original.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics graphics = Graphics.FromImage(copy))
                    {
                        graphics.CompositingMode = CompositingMode.SourceCopy;
                        graphics.DrawImage(original, new Rectangle(0, 0, copy.Width, copy.Height));
                    }
                    return copy;
                }
            }
        }

        internal static byte[] Jpeg(Bitmap picture, int longest)
        {
            double scale = Math.Min(1.0, (double)longest / Math.Max(picture.Width, picture.Height));
            int width = Math.Max(1, (int)Math.Round(picture.Width * scale));
            int height = Math.Max(1, (int)Math.Round(picture.Height * scale));
            using (Bitmap small = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (Graphics graphics = Graphics.FromImage(small))
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(picture, 0, 0, width, height);
                }
                ImageCodecInfo codec = Array.Find(ImageCodecInfo.GetImageEncoders(), found => found.FormatID == ImageFormat.Jpeg.Guid);
                using (EncoderParameters options = new EncoderParameters(1))
                using (MemoryStream output = new MemoryStream())
                {
                    options.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 80L);
                    small.Save(output, codec, options);
                    return output.ToArray();
                }
            }
        }

        internal static bool Black(Bitmap shot)
        {
            BitmapData picture = shot.LockBits(new Rectangle(0, 0, shot.Width, shot.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                byte[] row = new byte[shot.Width * 3];
                for (int y = 0; y < shot.Height; y++)
                {
                    Marshal.Copy(picture.Scan0 + y * picture.Stride, row, 0, row.Length);
                    foreach (byte value in row) if (value != 0) return false;
                }
                return true;
            }
            finally { shot.UnlockBits(picture); }
        }

        internal static void Smear(Bitmap shot, Bitmap mask, int left, int top, int width, int height)
        {
            Rectangle inside = Rectangle.Intersect(new Rectangle(left, top, width, height), new Rectangle(0, 0, shot.Width, shot.Height));
            if (inside.IsEmpty) return;
            BitmapData picture = shot.LockBits(new Rectangle(0, 0, shot.Width, shot.Height), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
            BitmapData cover = mask == null ? null : mask.LockBits(new Rectangle(0, 0, mask.Width, mask.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] row = new byte[picture.Stride];
                byte[] alpha = cover == null ? null : new byte[cover.Stride];
                for (int y = inside.Top; y < inside.Bottom; y++)
                {
                    IntPtr line = picture.Scan0 + y * picture.Stride;
                    Marshal.Copy(line, row, 0, row.Length);
                    if (cover != null) Marshal.Copy(cover.Scan0 + (y - top) * cover.Stride, alpha, 0, alpha.Length);
                    int x = inside.Left;
                    while (x < inside.Right)
                    {
                        if (cover != null && alpha[(x - left) * 4 + 3] <= 8) { x++; continue; }
                        int start = x;
                        while (x < inside.Right && (cover == null || alpha[(x - left) * 4 + 3] > 8)) x++;
                        int before = start - 1;
                        int after = x;
                        for (int i = start; i < after; i++)
                        {
                            double share = (i - before) / (double)(after - before);
                            for (int c = 0; c < 3; c++)
                            {
                                int from = before >= 0 ? row[before * 3 + c] : after < shot.Width ? row[after * 3 + c] : 128;
                                int to = after < shot.Width ? row[after * 3 + c] : from;
                                row[i * 3 + c] = (byte)(from + (to - from) * share);
                            }
                        }
                    }
                    Marshal.Copy(row, 0, line, row.Length);
                }
            }
            finally
            {
                shot.UnlockBits(picture);
                if (cover != null) mask.UnlockBits(cover);
            }
        }

        internal static bool ShownCopy(Graphics graphics, Point from, Point to, Size size)
        {
            try { graphics.CopyFromScreen(from, to, size); return true; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        internal static Bitmap GrabScreen(Rectangle area)
        {
            Bitmap shot = new Bitmap(area.Width, area.Height, PixelFormat.Format24bppRgb);
            try
            {
                using (Graphics graphics = Graphics.FromImage(shot)) graphics.CopyFromScreen(area.Location, Point.Empty, area.Size);
                return shot;
            }
            catch { shot.Dispose(); throw; }
        }
    }
}
