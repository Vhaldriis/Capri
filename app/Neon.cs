using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class CapriMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(26, 27, 31); } }
        public override Color ImageMarginGradientBegin { get { return ToolStripDropDownBackground; } }
        public override Color ImageMarginGradientEnd { get { return ToolStripDropDownBackground; } }
        public override Color MenuItemSelected { get { return Color.FromArgb(65, 69, 53); } }
        public override Color MenuItemBorder { get { return Color.FromArgb(167, 245, 88); } }
        public override Color CheckBackground { get { return Color.FromArgb(65, 69, 53); } }
    }

    internal static class Neon
    {
        internal static readonly Color Void = Color.FromArgb(7, 8, 13);
        internal static readonly Color Panel = Color.FromArgb(13, 15, 22);
        internal static readonly Color Line = Color.FromArgb(40, 45, 62);
        internal static readonly Color Crimson = Color.FromArgb(255, 20, 70);
        internal static readonly Color Green = Color.FromArgb(0, 255, 110);
        internal static readonly Color Blue = Color.FromArgb(40, 130, 255);
        internal static readonly Color Text = Color.FromArgb(214, 224, 236);
        internal static readonly Color Dim = Color.FromArgb(96, 106, 122);
        private static string face;

        internal static string Face
        {
            get
            {
                if (face != null) return face;
                face = "Segoe UI";
                foreach (FontFamily family in FontFamily.Families) if (family.Name == "Bahnschrift") face = "Bahnschrift";
                return face;
            }
        }

        internal static Font Font(float points) { return new Font(Face, points); }

        internal static GraphicsPath Cut(RectangleF box, float cut)
        {
            GraphicsPath path = new GraphicsPath();
            path.AddPolygon(new PointF[] { new PointF(box.Left + cut, box.Top), new PointF(box.Right, box.Top), new PointF(box.Right, box.Bottom - cut), new PointF(box.Right - cut, box.Bottom), new PointF(box.Left, box.Bottom), new PointF(box.Left, box.Top + cut) });
            return path;
        }

        internal static void Shape(Control control, float cut)
        {
            EventHandler apply = delegate
            {
                if (control.Width < 2 || control.Height < 2) return;
                using (GraphicsPath path = Cut(new RectangleF(0, 0, control.Width, control.Height), cut))
                {
                    Region old = control.Region;
                    control.Region = new Region(path);
                    if (old != null) old.Dispose();
                }
            };
            control.SizeChanged += apply;
            control.HandleCreated += apply;
        }

        internal static void Outline(Graphics graphics, RectangleF box, float cut, Color edge, Color accent)
        {
            SmoothingMode saved = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Cut(box, cut))
            {
                using (Pen glow = new Pen(Color.FromArgb(34, edge), 4f)) graphics.DrawPath(glow, path);
                using (Pen line = new Pen(Color.FromArgb(215, edge), 1f)) graphics.DrawPath(line, path);
            }
            using (Pen mark = new Pen(accent, 2f))
            {
                graphics.DrawLine(mark, box.Left, box.Top + cut, box.Left + cut, box.Top);
                graphics.DrawLine(mark, box.Right, box.Bottom - cut, box.Right - cut, box.Bottom);
            }
            graphics.SmoothingMode = saved;
        }
    }

    internal sealed class NeonRenderer : ToolStripProfessionalRenderer
    {
        internal NeonRenderer() : base(new CapriMenuColors()) { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using (Brush fill = new SolidBrush(Neon.Panel)) e.Graphics.FillRectangle(fill, e.AffectedBounds); }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is ToolStripDropDown) Neon.Outline(e.Graphics, new RectangleF(0.5f, 0.5f, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1), 10, Neon.Crimson, Neon.Green);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (Brush fill = new SolidBrush(Neon.Panel)) e.Graphics.FillRectangle(fill, e.AffectedBounds);
            using (Pen line = new Pen(Neon.Line)) e.Graphics.DrawLine(line, e.AffectedBounds.Right - 1, e.AffectedBounds.Top + 8, e.AffectedBounds.Right - 1, e.AffectedBounds.Bottom - 8);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            Rectangle box = new Rectangle(2, e.Item.ContentRectangle.Top, e.Item.Width - 4, e.Item.ContentRectangle.Height);
            using (Brush fill = new SolidBrush(Color.FromArgb(48, 10, 26))) e.Graphics.FillRectangle(fill, box);
            using (Brush bar = new SolidBrush(Neon.Crimson)) e.Graphics.FillRectangle(bar, box.Left, box.Top, 3, box.Height);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (e.Item.Name == "title")
            {
                using (Font mono = new Font("Consolas", 9.5f, FontStyle.Bold)) TextRenderer.DrawText(e.Graphics, e.Text, mono, e.TextRectangle, Neon.Crimson, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }
            e.TextColor = !e.Item.Enabled ? Neon.Dim : e.Item.Selected ? Color.White : Neon.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle box = e.ImageRectangle;
            float cx = box.Left + box.Width / 2f, cy = box.Top + box.Height / 2f, r = 5f;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Brush fill = new SolidBrush(e.Item.Enabled ? Neon.Green : Neon.Dim))
                e.Graphics.FillPolygon(fill, new PointF[] { new PointF(cx, cy - r), new PointF(cx + r, cy), new PointF(cx, cy + r), new PointF(cx - r, cy) });
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen line = new Pen(Neon.Line)) e.Graphics.DrawLine(line, 6, y, e.Item.Width - 6, y);
            using (Pen mark = new Pen(Neon.Crimson, 2f)) e.Graphics.DrawLine(mark, 6, y, 20, y);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item.Selected && e.Item.Enabled ? Neon.Crimson : Neon.Dim;
            base.OnRenderArrow(e);
        }
    }
}
