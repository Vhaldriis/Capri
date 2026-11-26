using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Automation;

namespace CapriDesktop
{
    internal sealed class MovementController
    {
        private readonly Companion owner;

        internal MovementController(Companion owner)
        {
            this.owner = owner;
        }

        internal void Walk(double now)
        {
            double step = Math.Max(0, Math.Min(0.05, now - owner.walkStep));
            owner.walkStep = now;
            int gap = owner.walkTo - owner.anchor.X;
            owner.walkCarry += owner.preferences.Size * 0.42 * step;
            int move = (int)owner.walkCarry;
            owner.walkCarry -= move;
            if (Math.Abs(gap) <= move) { owner.anchor.X = owner.walkTo; owner.EndWalk(); return; }
            owner.anchor.X += Math.Sign(gap) * move;
            owner.leanAngle = owner.leanAngle * 0.85 + Math.Sign(gap) * 2.5 * 0.15;
        }

        internal void Tumble(double now)
        {
            double step = Math.Max(0, Math.Min(0.05, now - owner.fallStep));
            owner.fallStep = now;
            Point hip = owner.Hip();
            if (owner.fallTo == null) owner.fallTo = Ledges.Below(owner.Around(), hip, 0, int.MaxValue, 0, owner.Headroom());
            if (owner.fallTo == null) { owner.falling = false; owner.SavePreferences(); return; }
            owner.fallSpeed += owner.preferences.Size * 11 * step;
            int drop = (int)Math.Ceiling(owner.fallSpeed * step);
            if (hip.Y + drop >= owner.fallTo.Y) Land(owner.fallTo);
            else owner.anchor.Y += drop;
        }

        internal bool Drop()
        {
            if (owner.preferences.NoSitting || owner.onPanel) return false;
            Ledge target = Perch(owner.Around(), owner.Hip());
            if (target == null) return false;
            owner.falling = true;
            owner.fallTo = target;
            owner.fallSpeed = 0;
            owner.fallStep = owner.clock.Elapsed.TotalSeconds;
            owner.frames.Start();
            return true;
        }

        internal void Land(Ledge ledge, bool arriving = false)
        {
            owner.fallTo = null;
            owner.walking = false;
            if (ledge.Window != IntPtr.Zero)
            {
                Rectangle bounds;
                if (!Ledges.Showing(ledge.Window, out bounds) || !Ledges.Seatable(ledge.Window, bounds)) return;
                if (bounds != ledge.Bounds) { ledge.Left = bounds.Left; ledge.Right = bounds.Right; ledge.Y = bounds.Top; ledge.Bounds = bounds; }
            }
            owner.falling = false;
            owner.coveredSince = -1;
            owner.seatLost = -1;
            int x = ledge.Icon.IsEmpty ? Math.Max(ledge.Left + 8, Math.Min(owner.Hip().X, ledge.Right - 8)) : ledge.Icon.Left + ledge.Icon.Width / 2;
            Rectangle area = Screen.FromPoint(new Point(x, ledge.Y - 1)).WorkingArea;
            int rightmost = area.Right - (int)Math.Ceiling(owner.preferences.Size * (owner.PerchedBody.Right - owner.SitX));
            if (ledge.Icon.IsEmpty && ledge.Right >= area.Right - 8 && owner.BodyOnScreen(owner.anchor, owner.Body).Right >= area.Right - 2) x = rightmost;
            x = Math.Max(area.Left + (int)Math.Ceiling(owner.preferences.Size * (owner.SitX - owner.PerchedBody.Left)), Math.Min(x, rightmost));
            owner.seat = ledge;
            owner.leanAngle = 0;
            owner.anchor = owner.Seated(x, ledge.Y);
            owner.Play(arriving && owner.preferences.Motion && !owner.instant ? owner.perchArrive : owner.perchGlitch);
            owner.SavePreferences();
        }

        internal Ledge Perch(IEnumerable<Ledge> ledges, Point hip)
        {
            return Ledges.Below(ledges, hip, Math.Max(32, (int)(owner.preferences.Size * 0.45f)), Math.Max(160, owner.preferences.Size), 24, owner.Headroom());
        }

        internal int Headroom() { return (int)Math.Ceiling(owner.preferences.Size * (Companion.SitY - owner.PerchedBody.Top)); }

        internal void HoldSeat(double now)
        {
            if (owner.seat.Window == IntPtr.Zero) return;
            Rectangle bounds;
            if (!Ledges.Showing(owner.seat.Window, out bounds) || !Ledges.Seatable(owner.seat.Window, bounds))
            {
                if (owner.seatLost < 0) owner.seatLost = now;
                if (!Ledges.Alive(owner.seat.Window) || now - owner.seatLost >= 0.3) owner.StandUp();
                return;
            }
            owner.seatLost = -1;
            if (bounds == owner.seat.Bounds) return;
            int dx = bounds.Width == owner.seat.Bounds.Width ? bounds.Left - owner.seat.Bounds.Left : 0;
            int x = Math.Max(bounds.Left + 8, Math.Min(owner.Hip().X + dx, bounds.Right - 8));
            owner.seat.Bounds = bounds;
            owner.seat.Left = bounds.Left;
            owner.seat.Right = bounds.Right;
            owner.seat.Y = bounds.Top;
            if (!owner.walking) { owner.anchor = owner.Seated(x, bounds.Top); return; }
            int was = owner.anchor.X;
            owner.anchor = owner.Standing(x, bounds.Top);
            owner.walkTo += owner.anchor.X - was;
            int edge = owner.Standing(bounds.Right - (int)(owner.preferences.Size * 0.41f) - 8, bounds.Top).X;
            owner.walkTo = Math.Max(owner.Standing(bounds.Left + (int)(owner.preferences.Size * 0.1f) + 8, bounds.Top).X, Math.Min(owner.walkTo, edge));
        }

        internal void CheckSeat(double now)
        {
            if (owner.seat == null || owner.falling || owner.seat.Floor) return;
            if (!owner.seat.Icon.IsEmpty && now - owner.iconsAt > 2) RefreshIcons();
            if (!Ledges.Covered(owner.seat, owner.Hip().X, owner.Skip())) { owner.coveredSince = -1; return; }
            if (owner.coveredSince < 0) owner.coveredSince = now;
            if (now - owner.coveredSince >= 0.7) owner.StandUp();
        }

        internal void RefreshIcons()
        {
            if (owner.iconsBusy) return;
            owner.iconsBusy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<Rectangle> found;
                try { found = Ledges.Icons(); } catch { found = new List<Rectangle>(); }
                owner.Post(delegate
                {
                    owner.iconsBusy = false;
                    owner.icons = found;
                    owner.iconsAt = owner.clock.Elapsed.TotalSeconds;
                    if (owner.seat != null && !owner.seat.Icon.IsEmpty && !owner.falling && !found.Contains(owner.seat.Icon)) owner.StandUp();
                });
            });
        }

        internal void Hop(Ledge spot, int x)
        {
            owner.hanging = false;
            owner.walking = false;
            owner.seat = null;
            owner.anchor = owner.Seated(x, spot.Y);
            Land(spot, true);
            if (owner.seat != spot) { owner.anchor = owner.KeepOnScreen(owner.anchor); owner.Play(owner.arrive); owner.dropAfter = true; }
            owner.Static(false, null);
            owner.frames.Start();
        }

        internal void Face()
        {
            Point hip = owner.Hip();
            int room = Screen.FromPoint(hip).WorkingArea.Right - hip.X;
            bool left = room < owner.preferences.Size * (owner.facingLeft ? 0.9f : 0.6f);
            if (left == owner.facingLeft) return;
            owner.facingLeft = left;
            owner.anchor = new Point(owner.anchor.X + hip.X - owner.Hip().X, owner.anchor.Y);
            owner.Location = owner.anchor;
            owner.Static(false, null);
        }

        internal bool Stroll()
        {
            if (owner.walking || owner.riding || owner.onPanel || owner.falling || owner.hanging || owner.dragging || owner.outro != null || (owner.seat != null && (owner.seat.Free || !owner.seat.Icon.IsEmpty))) return false;
            int size = owner.preferences.Size;
            Point hip = owner.Hip();
            Rectangle area = Screen.FromPoint(hip).WorkingArea;
            int from, to, at;
            if (owner.seat != null)
            {
                if (owner.seat.Y - (int)(size * Companion.StandY) < Screen.FromPoint(hip).Bounds.Top) return false;
                from = Math.Max(owner.seat.Left, area.Left) + (int)(size * 0.1f) + 8;
                to = Math.Min(owner.seat.Right, area.Right) - (int)(size * 0.41f) - 8;
                at = hip.X;
            }
            else
            {
                from = area.Left - Companion.PaddingSize - (int)(size * owner.Body.Left);
                to = area.Right - Companion.PaddingSize - (int)Math.Ceiling(size * owner.Body.Right);
                at = owner.anchor.X;
            }
            int target = AnimationUtil.WalkTarget(at, from, to, size, owner.random.NextDouble(), owner.random.NextDouble());
            if (target == at) return false;
            if (owner.seat != null) { owner.anchor = owner.Standing(hip.X, owner.seat.Y); target -= hip.X - owner.anchor.X; }
            owner.walking = true;
            owner.walkTo = target;
            owner.walkStep = owner.clock.Elapsed.TotalSeconds;
            owner.walkCarry = 0;
            owner.Play(owner.walk);
            owner.frames.Start();
            return true;
        }

        internal bool Blink()
        {
            if (owner.walking || owner.riding || owner.falling || owner.hanging || owner.dragging || owner.outro != null || owner.seat == null || owner.seat.Free || !owner.seat.Icon.IsEmpty) return false;
            int size = owner.preferences.Size;
            Point hip = owner.Hip();
            Rectangle area = Screen.FromPoint(hip).WorkingArea;
            int from = Math.Max(owner.seat.Left, area.Left) + (int)(size * 0.1f) + 8;
            int to = Math.Min(owner.seat.Right, area.Right) - (int)(size * 0.41f) - 8;
            int target = AnimationUtil.WalkTarget(hip.X, from, to, size, owner.random.NextDouble(), owner.random.NextDouble());
            if (target == hip.X) return false;
            Ledge spot = owner.seat;
            owner.GlitchOut(delegate { Hop(spot, target); }, false);
            return true;
        }

        internal bool Wander()
        {
            List<Ledge> spots = Spots();
            if (spots.Count == 0) return false;
            Ledge spot = spots[owner.random.Next(spots.Count)];
            int margin = owner.preferences.Size / 4;
            int x = spot.Left + margin + owner.random.Next(Math.Max(1, spot.Right - spot.Left - 2 * margin));
            owner.GlitchOut(delegate { Hop(spot, x); }, false);
            return owner.seat == spot;
        }

        private List<Ledge> Spots()
        {
            List<Ledge> spots = new List<Ledge>();
            int room = owner.Headroom();
            foreach (Ledge ledge in owner.Around())
            {
                if (!ledge.Icon.IsEmpty || ledge.Right - ledge.Left < owner.preferences.Size / 2) continue;
                if (owner.seat != null && ledge.Window == owner.seat.Window && ledge.Floor == owner.seat.Floor) continue;
                if (ledge.Y - room < Screen.FromPoint(new Point(ledge.Left, ledge.Y)).Bounds.Top) continue;
                spots.Add(ledge);
            }
            return spots;
        }
    }
}
