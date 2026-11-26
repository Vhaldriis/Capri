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
    internal sealed class JobController
    {
        private readonly Companion owner;

        internal JobController(Companion owner)
        {
            this.owner = owner;
        }

        // One job holds the mouse at a time. Another waits its turn, so two never fight over the cursor.
        internal string RunJob(string task, string asked) { return Work(new Job(task, asked)); }

        internal string ResumeJob(string text)
        {
            Job waiting = owner.job;
            if (waiting == null || !waiting.Asking) return null;
            string said = text.Trim();
            if (Regex.IsMatch(said, @"^(yes|yeah|yep|yup|ya|yea|sure|ok|okay|do it|go ahead|go for it|send it|press it|oui)\b[\s.!,]*(please|pls|plz|choom)?[\s.!]*$", RegexOptions.IgnoreCase)) return Work(waiting);
            owner.job = null;
            if (Regex.IsMatch(said, @"^(no|nah|nope|don't|do not|stop|cancel|never mind|nevermind|leave it|non)\b", RegexOptions.IgnoreCase)) return "Okay, I left it alone.";
            return null;
        }

        internal string Work(Job running)
        {
            lock (owner.mouseGate) return Worked(running);
        }

        internal string Worked(Job running)
        {
            owner.job = running;
            running.Think = delegate(string system, string user, List<KeyValuePair<string, ToolArguments>> calls) { return owner.brain.Step(system, user, Computer.Tools, Computer.ClaudeTools, Computer.Listing, calls); };
            Cloud driver = owner.brain.Remote;
            running.Drive = owner.brain.Drives && driver.Model != owner.blindModel ? new Func<string, string, string, ClaudeReply>(owner.brain.Drive) : null;
            running.Blind = delegate { owner.blindModel = driver.Model; };
            running.Progress = delegate(string status) { owner.Post(delegate { owner.working = status + " Esc stops me."; owner.UpdateTalk(owner.clock.Elapsed.TotalSeconds); }); };
            running.Seen = delegate(Sight sight)
            {
                if (sight == null || sight.Window == IntPtr.Zero) return;
                IntPtr window = sight.Window;
                Rectangle bounds = sight.Bounds;
                string name = owner.AppName(sight);
                owner.Post(delegate { if (owner.job == running && owner.preferences.Motion && !owner.hidden) owner.takeover.Follow(window, name, bounds, owner.preferences.Size / 240f); });
            };
            running.Busy = delegate(string what) { owner.Post(delegate { owner.taskPanel.Busy(running, what); }); };
            running.Stepped = delegate(JobStep step) { owner.Post(delegate { owner.taskPanel.Add(running, step); }); };
            Computer.PlacePointer(PointerHome());
            owner.Post(delegate { JobOn(running); });
            string result = null;
            try { result = running.Run(); return result; }
            finally
            {
                // However it ended, a held button is let go and their mouse handed back.
                Computer.Finish();
                if (owner.job == running && !running.Asking) owner.job = null;
                string outcome = running.Outcome ?? "failed";
                owner.Post(delegate { JobOff(running, outcome, result); });
            }
        }

        internal void JobOn(Job running)
        {
            owner.working = "On it. Esc stops me.";
            if (owner.typer.Visible) owner.typer.Hide();
            owner.pointing = true;
            if (!owner.hidden) owner.taskPanel.Begin(running, running.Words, Screen.FromControl(owner).WorkingArea);
            // Her pointer sets off from beside her on the panel.
            if (SitOnPanel()) Computer.PlacePointer(PointerHome());
            owner.herPointer.Begin(Computer.HerAt);
            PassThrough();
            owner.UpdateTalk(owner.clock.Elapsed.TotalSeconds);
        }

        // Asking them something counts as an end too, so her pointer is put away while they answer.
        // She stays on the panel until it fades.
        internal void JobOff(Job running, string outcome, string result)
        {
            owner.working = null;
            owner.pointing = false;
            owner.herPointer.End();
            PassThrough();
            owner.takeover.Release();
            owner.taskPanel.End(running, outcome, result);
        }

        // During a job she sits on the task panel instead of riding her pointer, which she'd hide. A ride they started carries on.
        internal bool SitOnPanel()
        {
            if (owner.onPanel) return true;
            if (owner.riding || owner.hidden || !owner.preferences.Motion || !owner.taskPanel.Showing || !owner.IsHandleCreated) return false;
            owner.Halt();
            owner.EndWalk();
            owner.panelHome = owner.anchor;
            owner.panelSeat = owner.seat;
            owner.panelHung = owner.hanging;
            owner.seat = null;
            owner.falling = false;
            owner.fallTo = null;
            owner.hanging = false;
            owner.dropAfter = false;
            owner.pendingClick = false;
            owner.clickDelay.Stop();
            owner.pressed = false;
            owner.dragging = false;
            owner.Capture = false;
            owner.leanAngle = 0;
            owner.onPanel = true;
            owner.taskPanel.Room = owner.Headroom();
            HoldPanel();
            owner.Location = owner.anchor;
            owner.Play(owner.perchGlitch);
            owner.frames.Start();
            owner.pill.Hide();
            // Above the panel, so she sits on it rather than behind it.
            Native.SetWindowPos(owner.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            return true;
        }

        // Keeps her on the panel's top edge, near its right end, as it grows a row or they drag it.
        internal void HoldPanel()
        {
            if (!owner.taskPanel.Showing) { LeavePanel(true); return; }
            Rectangle plate = owner.taskPanel.Plate;
            if (plate.IsEmpty) return;
            Rectangle area = Screen.FromRectangle(plate).WorkingArea;
            int x = plate.Right - plate.Width * 3 / 10;
            x = Math.Max(area.Left + (int)Math.Ceiling(owner.preferences.Size * (owner.SitX - owner.PerchedBody.Left)), Math.Min(x, area.Right - (int)Math.Ceiling(owner.preferences.Size * (owner.PerchedBody.Right - owner.SitX))));
            owner.anchor = owner.Seated(x, plate.Top);
        }

        // Off the panel: once it's gone she goes back to where she was before the job; going anywhere else she just leaves it.
        internal void LeavePanel(bool home)
        {
            if (!owner.onPanel) return;
            owner.onPanel = false;
            owner.taskPanel.Room = 0;
            if (!owner.preferences.OnTop && owner.IsHandleCreated) Native.SetWindowPos(owner.Handle, new IntPtr(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            if (!home) return;
            owner.anchor = owner.panelHome;
            owner.seat = owner.panelSeat;
            owner.hanging = owner.panelHung;
            owner.leanAngle = 0;
            if (owner.hidden || owner.IsDisposed) return;
            owner.Location = owner.anchor;
            owner.Play(owner.hanging ? owner.dangle : owner.seat != null ? owner.perchGlitch : owner.glitch);
            owner.frames.Start();
            if (owner.seat == null && !owner.hanging) owner.DropSoon();
        }

        // During a job her pill and bubble let clicks through. She and the task panel only do while their cursor is lent out
        // for one of her presses, so between presses they can drag her and the panel out of the way.
        internal void PassThrough()
        {
            foreach (Form form in new Form[] { owner, owner.pill, owner.box, owner.taskPanel })
            {
                if (!form.IsHandleCreated) continue;
                int style = Native.GetWindowLong(form.Handle, -20);
                if ((style & 0x80000) == 0) continue;
                bool through = owner.lentOut || (form == owner ? owner.riding : form != owner.taskPanel && owner.pointing);
                Native.SetWindowLong(form.Handle, -20, through ? style | 0x20 : style & ~0x20);
            }
        }

        // Called from her hands' thread as their cursor is lent out and handed back. Any drag of her or the panel stops,
        // so the press lands in the app underneath.
        internal void Lend(bool lent)
        {
            if (owner.InvokeRequired)
            {
                try
                {
                    IAsyncResult done = owner.BeginInvoke(new Action(delegate { Lend(lent); }));
                    // A busy UI thread gets a second to catch up before the press goes ahead anyway.
                    done.AsyncWaitHandle.WaitOne(1000);
                }
                catch (InvalidOperationException) { }
                return;
            }
            owner.lentOut = lent;
            if (lent)
            {
                owner.taskPanel.LetGo();
                if (owner.pressed) { owner.pressed = false; owner.dragging = false; owner.Capture = false; }
            }
            PassThrough();
        }

        private Point PointerHome()
        {
            if (owner.hidden || !owner.preferences.Motion) return Cursor.Position;
            return new Point(owner.anchor.X + Companion.PaddingSize + (int)(owner.preferences.Size * 0.267f) - 12, owner.anchor.Y + Companion.PaddingSize + (int)(owner.preferences.Size * 0.73f) + 12);
        }
    }
}
