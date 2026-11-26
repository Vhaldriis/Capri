using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class AnimationController
    {
        private readonly Companion owner;

        /// <summary>
        /// Creates a new animation controller for a companion.
        /// </summary>
        /// <param name="owner">The companion form this controller animates.</param>
        internal AnimationController(Companion owner)
        {
            this.owner = owner;
        }

        /// <summary>
        /// Advances the animation by one tick. Updates position, renders the frame, and manages frame timer.
        /// </summary>
        internal void Tick()
        {
            double now = owner.clock.Elapsed.TotalSeconds;
            if (!owner.communication.chatting && !owner.local && owner.preferences.WakeWord && !owner.ears.Listening)
            {
                try { owner.ears.Start(); owner.wakeListening = true; } catch (Exception error) { Brain.Log("animation", -1, "ears.Start: " + error.Message); }
            }
            if (owner.outro != null && now >= owner.outroAt) { Action next = owner.outro; owner.outro = null; next(); }
            if (owner.riding) FollowCursor(); else if (owner.onPanel) owner.jobController.HoldPanel(); else if (owner.falling) owner.movement.Tumble(now); else if (owner.seat != null) owner.movement.HoldSeat(now);
            if (owner.walking) owner.movement.Walk(now);
            if (!owner.riding && !owner.dragging && !owner.walking && !owner.falling && owner.outro == null && owner.clip != owner.arrive && owner.clip != owner.leave) owner.movement.Face();
            RenderFrame();
            if (!owner.riding && !owner.dragging && !owner.walking && owner.outro == null && !owner.preferences.Motion && owner.clip == owner.idle && owner.speech == null && owner.communication.talkState == TalkState.Off) owner.frames.Stop();
        }

        /// <summary>
        /// Plays a new animation clip, resetting cycle state.
        /// </summary>
        /// <param name="next">The clip to play.</param>
        internal void Play(Clip next)
        {
            owner.clip = next;
            owner.clipStart = owner.clock.Elapsed.TotalSeconds;
            owner.idleCycle = 0;
            owner.blinkWith = null;
            owner.danceLast = -1;
            owner.nodGain = 0;
            owner.veiled = false;
            owner.arrivalDue = next == owner.arrive || next == owner.perchArrive;
        }

        /// <summary>
        /// Advances the beat-following state for dancing animation.
        /// </summary>
        /// <param name="now">Current time in seconds.</param>
        /// <returns><c>true</c> if a beat just hit (for spawning music notes).</returns>
        internal bool FollowBeat(double now)
        {
            double bpm, beatAt;
            bool locked = owner.groove.Locked(out bpm, out beatAt);
            bool fresh = owner.danceLast < 0 || now - owner.danceLast > 0.5;
            double step = fresh ? 0 : now - owner.danceLast, was = owner.nodGain;
            owner.danceLast = now;
            if (locked) owner.danceBeat = 60 / bpm;
            owner.nodGain = locked ? Math.Min(1, owner.nodGain + step * 2) : Math.Max(0, owner.nodGain - step * 3);
            if ((!locked && owner.nodGain <= 0) || owner.danceBeat <= 0) return false;
            owner.dancePos += step / owner.danceBeat;
            if (locked)
            {
                double off = (now - beatAt) / owner.danceBeat - owner.dancePos;
                off -= Math.Floor(off + 0.5);
                owner.dancePos += fresh || was <= 0 ? off : Math.Max(-0.02, Math.Min(0.02, off));
            }
            bool hit = !fresh && was > 0 && owner.dancePos >= 1;
            owner.dancePos -= Math.Floor(owner.dancePos);
            return hit;
        }

        /// <summary>
        /// Adds a music note to the scene based on beat timing and gain.
        /// </summary>
        /// <param name="now">Current time in seconds.</param>
        /// <param name="hit">Whether a beat just hit.</param>
        internal void Jam(double now, bool hit)
        {
            owner.notes.RemoveAll(delegate(Note note) { return now - note.Born > NoteLife || now < note.Born; });
            bool due = owner.nodGain > 0.5 ? hit && (owner.danceBeat >= 0.55 || ++owner.noteBeats % 2 == 0) : owner.nodGain <= 0 && now >= owner.nextNote;
            if (!due || owner.notes.Count >= 5) return;
            owner.nextNote = now + 1.3 + owner.random.NextDouble() * 0.6;
            if (owner.random.NextDouble() < 0.75) owner.noteSide = -owner.noteSide;
            owner.notes.Add(new Note { Born = now, Side = owner.noteSide, Shape = owner.random.Next(3), Seed = owner.random.NextDouble() * 100 });
        }

        /// <summary>
        /// Calculates the current head nod depth based on beat position.
        /// </summary>
        /// <returns>Nod depth value (0 = no nod, higher = deeper nod).</returns>
        internal float NodDepth()
        {
            if (owner.nodGain <= 0) return 0;
            double rise = owner.dancePos < 0.45 ? 1 - owner.dancePos / 0.45 : 0, fall = owner.dancePos > 0.75 ? (owner.dancePos - 0.75) / 0.25 : 0;
            return (float)(owner.nodGain * (rise * rise + fall * fall));
        }

        /// <summary>
        /// Advances the animation clip to the current frame index based on time.
        /// </summary>
        /// <param name="now">Current time in seconds.</param>
        /// <returns>The current cell index within the clip.</returns>
        internal int Advance(double now)
        {
            bool seated = owner.clip == owner.perch || owner.clip == owner.perchGlitch || owner.clip == owner.perchDance || owner.clip == owner.perchArrive || owner.clip == owner.perchLeave;
            bool perched = owner.riding || owner.onPanel || owner.seat != null;
            if (perched && !seated && !owner.walking) Play(owner.perch);
            if ((!perched && seated) || (owner.clip == owner.dangle && !owner.dragging && !owner.falling && !owner.hanging)) Play(owner.idle);
            int index = (int)((now - owner.clipStart) * owner.clip.Fps);
            if (owner.clip == owner.leave || owner.clip == owner.perchLeave) return Math.Min(index, owner.clip.Count - 1);
            if ((owner.clip == owner.glitch && index >= owner.glitch.Count) || (owner.clip == owner.wake && index >= owner.wake.Count) || (owner.clip == owner.grin && index >= owner.grin.Count * 2)) { Play(owner.idle); index = 0; }
            if (owner.clip == owner.arrive && index >= owner.arrive.Count)
            {
                Play(owner.idle);
                index = 0;
                if (owner.dropAfter) { owner.dropAfter = false; if (owner.spawnFall) Fall(); else if (!owner.movement.Drop()) owner.SavePreferences(); }
            }
            if ((owner.clip == owner.perchGlitch && index >= owner.perchGlitch.Count) || (owner.clip == owner.perchArrive && index >= owner.perchArrive.Count)) { Play(owner.perch); index = 0; }
            if (owner.dropAfter && owner.clip != owner.arrive && owner.clip != owner.glitch)
            {
                owner.dropAfter = false;
                if (!owner.riding && !owner.dragging && !owner.hanging && !owner.hidden && owner.seat == null && !owner.movement.Drop()) owner.SavePreferences();
            }
            if (owner.clip == owner.dance || owner.clip == owner.perchDance) { Jam(now, FollowBeat(now)); return index % owner.clip.Count; }
            if (owner.clip != owner.idle && owner.clip != owner.perch) return index % owner.clip.Count;
            if (!owner.preferences.Motion) return 0;
            int cycle = index / owner.clip.Count;
            if (cycle != owner.idleCycle)
            {
                owner.idleCycle = cycle;
                double roll = owner.random.NextDouble();
                owner.blinkWith = roll < 0.1 ? (owner.clip == owner.perch ? owner.perchBlinkGlitch : owner.blinkGlitch) : roll < 0.55 ? (owner.clip == owner.perch ? owner.perchBlink : owner.blink) : null;
                if (now >= owner.nextGlitch && owner.speech == null && owner.communication.talkState == TalkState.Off) { owner.nextGlitch = now + 30 + owner.random.NextDouble() * 30; Play(owner.clip == owner.perch ? owner.perchGlitch : owner.glitch); return 0; }
            }
            return index % owner.clip.Count;
        }

        /// <summary>
        /// Renders the current animation frame to the layered window.
        /// </summary>
        internal void RenderFrame()
        {
            if (!owner.IsHandleCreated || owner.hidden || owner.IsDisposed) return;
            double now = owner.clock.Elapsed.TotalSeconds;
            int cell = Advance(now);
            if (owner.arrivalDue)
            {
                owner.arrivalDue = false;
                if ((owner.clip == owner.arrive || owner.clip == owner.perchArrive) && !owner.instant && owner.preferences.Motion) Arrival(now);
            }
            Clip shown = owner.clip;
            Clip? blink = owner.blinkWith;
            if ((owner.clip == owner.idle || owner.clip == owner.perch) && blink != null && cell >= BlinkFrom && cell < BlinkFrom + blink.Count) { shown = blink; cell -= BlinkFrom; }
            int talk = MouthCell(now, shown);
            Bitmap next = new Bitmap(owner.Width, owner.Height, PixelFormat.Format32bppPArgb);
            using (Graphics graphics = Graphics.FromImage(next)) Draw(graphics, shown, cell, talk);
            Native.DrawLayered(owner.Handle, next, owner.anchor);
            Bitmap old = owner.frame;
            owner.frame = next;
            if (old != null) old.Dispose();
            UpdateTalk(now);
            if (owner.pill.Visible) owner.UpdatePill(now);
        }

        /// <summary>
        /// Starts speaking the given text, updating the mouth animation.
        /// </summary>
        /// <param name="text">The text to speak, or null to stop speaking.</param>
        internal void Say(string text)
        {
            owner.speech = string.IsNullOrEmpty(text) ? null : text;
            owner.speechStart = owner.clock.Elapsed.TotalSeconds;
            owner.mouths = null;
            if (owner.speech != null) EndWalk();
            if (owner.speech != null && (owner.clip == owner.sleep || owner.clip == owner.wake || owner.clip == owner.glitch || owner.clip == owner.grin || owner.clip == owner.dance || owner.clip == owner.perchDance)) Play(owner.idle);
            UpdateAnimation();
        }

        /// <summary>
        /// Returns the mouth cell index for the current speech at the given time.
        /// </summary>
        /// <param name="now">Current time in seconds.</param>
        /// <param name="shown">The clip currently being shown.</param>
        /// <returns>The mouth cell index, or -1 if not speaking.</returns>
        internal int MouthCell(double now, Clip shown)
        {
            if (owner.communication.chatting && owner.speaker.Busy) return owner.clip == owner.idle && shown != owner.blinkGlitch ? owner.speaker.Shape() : -1;
            if (owner.speech == null) return -1;
            int step = (int)((now - owner.speechStart) * MouthRate);
            string? speech = owner.speech;
            if (owner.mouths != null)
            {
                if (step >= owner.mouths.Length) { owner.speech = null; owner.mouths = null; return -1; }
                return owner.clip == owner.idle && shown != owner.blinkGlitch ? owner.mouths[step] : -1;
            }
            int letter = (int)(step / MouthRate * LettersPerSecond);
            if (letter >= speech.Length) { owner.speech = null; return -1; }
            return owner.clip == owner.idle && shown != owner.blinkGlitch ? AnimationUtil.MouthFor(speech[letter], step) : -1;
        }

        /// <summary>
        /// Plays the arrival animation (shatter + beam effect).
        /// </summary>
        /// <param name="now">Current time in seconds.</param>
        internal void Arrival(double now)
        {
            Bitmap target = new Bitmap(owner.Width, owner.Height, PixelFormat.Format32bppPArgb);
            using (Graphics graphics = Graphics.FromImage(target)) Draw(graphics, owner.clip == owner.perchArrive ? owner.perch : owner.idle, 0);
            owner.shatter.Play(target, owner.anchor, Screen.FromPoint(new Point(owner.anchor.X + owner.Width / 2, owner.anchor.Y + owner.Height / 2)).Bounds, false, owner.preferences.Size);
            owner.veilUntil = now + Shatter.Handoff;
        }

        /// <summary>
        /// Draws the current animation frame to the given graphics context.
        /// </summary>
        /// <param name="graphics">The graphics context to draw on.</param>
        /// <param name="shown">The clip to draw.</param>
        /// <param name="cell">The current cell index.</param>
        /// <param name="talk">The mouth cell index (-1 for no mouth).</param>
        internal void Draw(Graphics graphics, Clip shown, int cell, int talk = -1)
        {
            if (owner.veiled || owner.clock.Elapsed.TotalSeconds < owner.veilUntil) return;
            graphics.CompositingMode = CompositingMode.SourceOver;
            graphics.CompositingQuality = CompositingQuality.HighQuality;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.SmoothingMode = SmoothingMode.HighQuality;
            double now = owner.clock.Elapsed.TotalSeconds;
            bool settled = owner.preferences.Motion && !owner.dragging && owner.clip != owner.dangle && owner.clip != owner.sleep;
            float breathe = settled ? (float)Math.Sin(now * 1.75) * 2.2f : 0;
            float tilt = settled ? (float)Math.Sin(now * 0.95) * 0.65f : 0;
            graphics.TranslateTransform(owner.Width / 2f, owner.Height / 2f + breathe);
            graphics.RotateTransform(tilt + (float)owner.leanAngle);
            if (owner.facingLeft) graphics.ScaleTransform(-1, 1);
            int width = shown.Strip.Width / shown.Count;
            float tall = owner.preferences.Size * shown.Height;
            float wide = tall * width / shown.Strip.Height;
            if (shown == owner.walk && owner.walking && owner.preferences.Motion) Wisp(graphics, now, Math.Sign(owner.walkTo - owner.anchor.X) * (owner.facingLeft ? -1 : 1), wide, tall);
            float nod = shown == owner.dance || shown == owner.perchDance ? NodDepth() : 0;
            if (nod > 0.002f) AnimationUtil.Nod(graphics, shown.Strip, cell, width, wide, tall, nod, shown == owner.perchDance);
            else graphics.DrawImage(shown.Strip, new RectangleF(-wide / 2f, -tall / 2f, wide, tall), new RectangleF(cell * width, 0, width, shown.Strip.Height), GraphicsUnit.Pixel);
            if (talk >= 0) graphics.DrawImage(owner.mouth.Strip, new RectangleF(-wide / 2f, -tall / 2f, wide, tall), new RectangleF(talk * width, 0, width, owner.mouth.Strip.Height), GraphicsUnit.Pixel);
            if (owner.notes.Count > 0 && owner.preferences.Motion) Notes(graphics, now, owner.seat != null || owner.riding || owner.onPanel);
        }

        /// <summary>
        /// Draws floating music notes above the character's head.
        /// </summary>
        /// <param name="graphics">The graphics context to draw on.</param>
        /// <param name="now">Current time in seconds.</param>
        /// <param name="sitting">Whether the character is sitting.</param>
        internal void Notes(Graphics graphics, double now, bool sitting)
        {
            GraphicsPath[] shapes = AnimationUtil.NoteShapes();
            float size = owner.preferences.Size, high = size * 0.095f;
            float startY = sitting ? -0.1f * size : -0.25f * size, outX = sitting ? 0.33f * size : 0.36f * size;
            Color mint = Color.FromArgb(80, 230, 170), ink = Color.FromArgb(8, 6, 10);
            GraphicsState saved = graphics.Save();
            foreach (Note note in owner.notes)
            {
                double age = now - note.Born, t = age / NoteLife;
                if (t < 0 || t >= 1) continue;
                float pop = t < 0.08 ? (float)(t / 0.08 * 1.3) : t < 0.18 ? (float)(1.3 - (t - 0.08) / 0.1 * 0.3) : 1;
                int alpha = (int)(255 * (t < 0.65 ? 1 : (1 - t) / 0.35));
                float x = note.Side * (outX + (float)(0.05 * t + 0.035 * Math.Sin(t * 5 + note.Seed)) * size);
                float y = startY - (float)(0.28 * t) * size;
                float angle = note.Side * (float)(12 + 10 * Math.Sin(note.Seed + t * 4));
                long tick = (long)(age * 30) + (long)(note.Seed * 1000);
                bool spike = (tick * 2654435761L & 1023) < 180;
                float split = (float)(1.5 + 1.5 * Math.Abs(Math.Sin(note.Seed * 7 + age * 23))) * size / 240 * (spike ? 2.5f : 1);
                Action<float, float, Color, bool> mark = delegate(float dx, float dy, Color colour, bool outline)
                {
                    graphics.ResetTransform();
                    graphics.TranslateTransform(owner.Width / 2f + x + dx, owner.Height / 2f + y + dy);
                    graphics.RotateTransform(angle);
                    graphics.ScaleTransform(high * pop, high * pop);
                    if (outline)
                        using (Pen edge = new Pen(colour, 0.09f)) { edge.LineJoin = LineJoin.Round; graphics.DrawPath(edge, shapes[note.Shape]); }
                    else using (Brush fill = new SolidBrush(colour)) graphics.FillPath(fill, shapes[note.Shape]);
                };
                mark(0, 0, Color.FromArgb(alpha * 3 / 4, ink), true);
                mark(-split, 0, Color.FromArgb(alpha * 3 / 5, mint), false);
                mark(split, 0, Color.FromArgb(alpha * 3 / 5, Look.Red), false);
                mark(0, 0, Color.FromArgb(alpha, Look.Pink), false);
                if (!spike) continue;
                graphics.ResetTransform();
                float band = owner.Height / 2f + y + (float)((tick % 5) - 2) * high * 0.15f;
                graphics.SetClip(new RectangleF(0, band, owner.Width, high * 0.22f));
                mark(note.Side * split * 2.5f, 0, Color.FromArgb(alpha, Look.Red), false);
                graphics.ResetClip();
                graphics.ResetTransform();
                float bit = Math.Max(2, size / 100);
                using (Brush square = new SolidBrush(Color.FromArgb(alpha * 2 / 3, (tick & 1) == 0 ? Look.Pink : mint)))
                    for (int i = 0; i < 3; i++) graphics.FillRectangle(square, owner.Width / 2f + x + (float)Math.Sin(tick + i * 2.1) * high * 0.9f, owner.Height / 2f + y + (float)Math.Cos(tick * 1.3 + i) * high * 0.7f, bit, bit);
            }
            graphics.Restore(saved);
        }

        /// <summary>
        /// Draws a trailing "wisp" effect behind the character while walking.
        /// </summary>
        /// <param name="graphics">The graphics context to draw on.</param>
        /// <param name="now">Current time in seconds.</param>
        /// <param name="way">Direction (-1 = left, 1 = right).</param>
        /// <param name="wide">Width of the character.</param>
        /// <param name="tall">Height of the character.</param>
        internal void Wisp(Graphics graphics, double now, int way, float wide, float tall)
        {
            if (way == 0) return;
            float scale = owner.preferences.Size / 240f;
            float back = -way * wide * 0.1f;
            float reach = 78 * scale;
            Color[] colours = { Look.Pink, Look.Red, Color.FromArgb(80, 230, 170) };
            float[] rows = { 0.06f, 0.18f, 0.3f };
            for (int i = 0; i < rows.Length; i++)
            {
                float length = reach * (0.55f + 0.45f * (float)Math.Sin(now * 7.5 + i * 2.1));
                float y = tall * rows[i] + 2.5f * scale * (float)Math.Sin(now * 11 + i * 1.7);
                float thick = Math.Max(1.5f, (i == 1 ? 3f : 2f) * scale);
                RectangleF streak = new RectangleF(way > 0 ? back - length : back, y, length, thick);
                using (LinearGradientBrush brush = new LinearGradientBrush(new PointF(back, 0), new PointF(back - way * (length + 1), 0), Color.FromArgb(i == 2 ? 90 : 130, colours[i]), Color.FromArgb(0, colours[i])))
                    graphics.FillRectangle(brush, streak);
            }
            for (int i = 0; i < 4; i++)
            {
                double drift = (now * 1.6 + i * 0.27) % 1;
                float x = back - way * (float)(drift * reach * 1.1);
                float y = tall * (0.04f + 0.09f * i) + (float)Math.Sin(now * 5 + i) * 3 * scale;
                float bit = (2 + i % 2 * 2) * scale;
                using (Brush square = new SolidBrush(Color.FromArgb((int)(150 * (1 - drift)), i % 2 == 0 ? Look.Pink : Look.Red))) graphics.FillRectangle(square, x - bit / 2, y, bit, bit);
            }
        }

        /// <summary>
        /// Plays a glitch-out animation and schedules an action to run when it completes.
        /// </summary>
        /// <param name="then">Action to run after the glitch-out animation finishes.</param>
        /// <param name="everywhere">Whether the effect covers everywhere.</param>
        internal void GlitchOut(Action then, bool everywhere = true)
        {
            if (owner.instant || owner.hidden || !owner.IsHandleCreated || !owner.preferences.Motion) { then(); return; }
            EndWalk();
            owner.falling = false;
            owner.fallTo = null;
            owner.dropAfter = false;
            owner.pendingClick = false;
            owner.clickDelay.Stop();
            Play(owner.seat != null || owner.riding || owner.onPanel ? owner.perchLeave : owner.leave);
            if (owner.frame != null) { owner.shatter.Play(new Bitmap(owner.frame), owner.anchor, Screen.FromPoint(new Point(owner.anchor.X + owner.Width / 2, owner.anchor.Y + owner.Height / 2)).Bounds, true, owner.preferences.Size); owner.veiled = true; }
            Static(everywhere, everywhere ? Cue.Leave : Cue.Hop);
            owner.outro = then;
            owner.outroAt = owner.clipStart + (owner.clip.Count + 1) / owner.clip.Fps;
            owner.frames.Start();
        }

        /// <summary>
        /// Plays a static tear effect with optional sound cue.
        /// </summary>
        /// <param name="everywhere">Whether the effect covers everywhere.</param>
        /// <param name="sound">Optional sound cue to play.</param>
        /// <param name="spawn">Whether this is a spawn effect.</param>
        internal void Static(bool everywhere, Cue? sound, bool spawn = false)
        {
            if (owner.instant || owner.hidden || !owner.preferences.Motion || !owner.IsHandleCreated) return;
            Rectangle body = BodyOnScreen(owner.anchor, owner.seat != null || owner.riding || owner.onPanel ? PerchedBody : Body);
            owner.tear.Burst(body, Screen.FromRectangle(body).Bounds, everywhere, spawn, owner.Handle);
            if (sound != null) Sfx.Play(sound.Value);
        }

        /// <summary>
        /// Updates the animation state (start/stop frame timer based on state).
        /// </summary>
        internal void UpdateAnimation()
        {
            if (!owner.preferences.Motion && !owner.riding && owner.seat == null && !owner.falling && owner.clip != owner.glitch && owner.clip != owner.dangle && owner.clip != owner.wake) Play(owner.idle);
            if ((owner.preferences.Motion || owner.riding || owner.seat != null || owner.falling || owner.clip != owner.idle || owner.speech != null || owner.communication.talkState != TalkState.Off) && !owner.hidden) owner.frames.Start(); else owner.frames.Stop();
            RenderFrame();
        }

        /// <summary>
        /// Moves the character to follow the cursor when riding.
        /// </summary>
        internal void FollowCursor()
        {
            Point cursor = Cursor.Position;
            Rectangle area = Screen.FromPoint(cursor).WorkingArea;
            int seatX = PaddingSize + (int)(owner.preferences.Size * 0.267f) - 12;
            int seatY = PaddingSize + (int)(owner.preferences.Size * 0.73f) + 12;
            Point target = Within(new Point(cursor.X - seatX, cursor.Y - seatY), area, PerchedBody);
            int nx = owner.anchor.X + (int)Math.Round((target.X - owner.anchor.X) * 0.25);
            int ny = owner.anchor.Y + (int)Math.Round((target.Y - owner.anchor.Y) * 0.25);
            double velocity = Math.Max(-8, Math.Min(8, (nx - owner.anchor.X) * 0.4));
            owner.leanAngle = owner.leanAngle * 0.8 + velocity * 0.2;
            owner.anchor = Within(new Point(nx, ny), area, PerchedBody);
        }

        /// <summary>
        /// Ends the walking state and settles the character.
        /// </summary>
        internal void EndWalk()
        {
            if (!owner.walking) return;
            Point hip = owner.Hip();
            owner.walking = false;
            owner.leanAngle = 0;
            if (owner.seat != null) { owner.anchor = owner.Seated(hip.X, owner.seat.Y); Play(owner.perchGlitch); }
            else Play(owner.idle);
            owner.SavePreferences();
        }

        /// <summary>
        /// Starts a falling animation sequence.
        /// </summary>
        internal void Fall()
        {
            owner.spawnFall = false;
            if (owner.riding || owner.onPanel || owner.dragging || owner.hanging || owner.hidden || owner.seat != null) return;
            owner.falling = true;
            owner.fallTo = null;
            owner.fallSpeed = 0;
            owner.fallStep = owner.clock.Elapsed.TotalSeconds;
            owner.frames.Start();
        }

        internal const int BlinkFrom = 9;
        internal const double NoteLife = 1.5;
        internal const double LettersPerSecond = 28;
        internal const double MouthRate = 12;
        internal const int PaddingSize = 36;

        private RectangleF Body => Facing(BodyRight);
        private RectangleF BodyRight => RectangleF.FromLTRB(0.25f, 0f, 0.76f, 1f);
        private RectangleF PerchedRight => RectangleF.FromLTRB(0.21f, 0.17f, 0.69f, 0.98f);
        private RectangleF PerchedBody => Facing(PerchedRight);

        private RectangleF Facing(RectangleF body) { return owner.facingLeft ? RectangleF.FromLTRB(1 - body.Right, body.Top, 1 - body.Left, body.Bottom) : body; }

        private Rectangle BodyOnScreen(Point point, RectangleF body)
        {
            int size = owner.preferences.Size;
            return Rectangle.FromLTRB(point.X + PaddingSize + (int)(size * body.Left), point.Y + PaddingSize + (int)(size * body.Top), point.X + PaddingSize + (int)Math.Ceiling(size * body.Right), point.Y + PaddingSize + (int)Math.Ceiling(size * body.Bottom));
        }

        private Point Within(Point point, Rectangle area, RectangleF body)
        {
            int size = owner.preferences.Size;
            int left = area.Left - PaddingSize - (int)(size * body.Left);
            int right = area.Right - PaddingSize - (int)Math.Ceiling(size * body.Right);
            int top = area.Top - PaddingSize - (int)(size * body.Top);
            int bottom = area.Bottom - PaddingSize - (int)Math.Ceiling(size * body.Bottom);
            return new Point(Math.Max(left, Math.Min(point.X, right)), Math.Max(top, Math.Min(point.Y, bottom)));
        }

        private void UpdateTalk(double now)
        {
            if (owner.communication.talkState == TalkState.Off) { if (owner.box.Visible) owner.box.Hide(); return; }
            int revealed = owner.communication.reply == null ? 0 : (int)((now - owner.communication.replyStart) * owner.pace);
            if (owner.communication.reply != null && revealed >= owner.communication.reply.Length && owner.communication.replyDone < 0)
            {
                owner.communication.replyDone = now;
                if (owner.communication.talkState == TalkState.Talking) owner.communication.talkState = TalkState.Online;
            }
            if (owner.communication.replyDone >= 0 && owner.box.Leaving < 0 && !owner.typer.Visible && !(owner.local && !owner.earsReady && owner.communication.asking == owner.earsNotice) && now > owner.voiceUntil && now > owner.communication.replyDone + BubbleHold(owner.communication.reply.Length)) owner.box.Leaving = now;
            if (owner.box.Leaving >= 0 && now - owner.box.Leaving > 0.25) { CloseTalk(); return; }
            if (!owner.box.Visible && owner.box.Opened < 0) owner.box.Opened = now;
            owner.box.State = owner.communication.talkState;
            owner.box.Heard = owner.communication.heard;
            owner.box.Reply = owner.communication.talkState == TalkState.Thinking ? (owner.working ?? (owner.slowWarned ? (owner.brain.Remote != null ? "Still thinking. Waiting for " + owner.brain.Remote.Company + "." : SlowLocal) : null)) : owner.communication.reply;
            owner.box.Revealed = revealed;
            float s = owner.communication.TalkScale();
            Point head = owner.communication.Head();
            Point feet = owner.communication.Feet();
            Rectangle area = Screen.FromPoint(head).WorkingArea;
            owner.box.Update(now, s, head, new Point(feet.X, feet.Y + (int)(44 * s)), area);
            if (owner.typer.Visible) owner.typer.Follow(owner.box.PanelOnScreen, area);
        }

        private void CloseTalk()
        {
            owner.voice.Stop();
            Sfx.Untype();
            owner.voiceUntil = 0;
            owner.communication.talkState = TalkState.Off;
            owner.communication.CheckEars(owner.clock.Elapsed.TotalSeconds);
            owner.thinkingSince = double.NaN;
            owner.slowWarned = false;
            owner.communication.reply = null;
            owner.communication.replyDone = -1;
            owner.box.Opened = -1;
            owner.box.Leaving = -1;
            if (owner.box.Visible) owner.box.Hide();
            owner.speech = null;
        }

        private double BubbleHold(int length) { return Math.Min(14, 4 + length * 0.05) * new[] { 0.5, 1, 2 }[owner.BubbleTime]; }

        private const string SlowLocal = "Still thinking. My brain runs on your PC, so this is slow.";
    }
}
