using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace CapriDesktop
{
    internal sealed class Clip
    {
        internal readonly Bitmap Strip;
        internal readonly int Count;
        internal readonly double Fps;
        internal readonly float Height;

        internal Clip(string name, int count, double fps, float height)
        {
            Count = count;
            Fps = fps;
            Height = height;
            Strip = ScreenUtil.LoadArt("Capri.Sprite." + name + ".png");
            if (Strip == null) throw new FileNotFoundException("Capri's " + name + " animation is missing. Rebuild with assets/sprites.");
        }

        internal Clip(Clip art)
        {
            Strip = art.Strip;
            Count = art.Count;
            Fps = art.Fps;
            Height = art.Height;
        }
    }

    internal sealed class Note
    {
        internal double Born;
        internal int Side;
        internal int Shape;
        internal double Seed;
    }
}
