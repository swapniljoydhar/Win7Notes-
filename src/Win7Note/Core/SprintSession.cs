using System;

namespace Win7Note
{
    // Sprint state machine for the status bar and the Writer's Zone: start,
    // pause, resume, reset, tick. Pure logic with no WinForms dependency, so
    // it is unit-testable directly (SelfTests: "Sprint session state machine").
    // The window keeps the timer, labels and the routine-session goal suffix;
    // this owns the numbers and the completion wording.
    public sealed class SprintSession
    {
        public int Remaining { get; private set; }
        public int TotalSeconds { get; private set; }
        public int StartWords { get; private set; }
        public bool Running { get; private set; }

        // Completion line ("Sprint done · +N words"); the window appends
        // routine-session goal text to it. Reset clears it.
        public string Result { get; set; }

        // True when no sprint is in flight and no result is showing — the state
        // in which SetSprintMinutes may quietly refresh the default readout.
        public bool IsIdle { get { return !Running && Remaining <= 0; } }

        // Start a fresh sprint (minutes are clamped by SprintClock), resume a
        // paused one, or pause the running one. Returns whether it runs after.
        public bool Toggle(int minutes, int currentWords)
        {
            if (Running)
            {
                Running = false;
                return false;
            }
            if (Remaining <= 0)
            {
                Remaining = SprintClock.ClampMinutes(minutes) * 60;
                TotalSeconds = Remaining;
                StartWords = currentWords;
                Result = null;
            }
            Running = true;
            return true;
        }

        public void Reset()
        {
            Running = false;
            Remaining = 0;
            Result = null;
        }

        public void ClearResult() { Result = null; }

        // Advance one second. Returns true only on the tick where the sprint
        // reaches zero — the caller then stops the timer and announces it.
        public bool Tick(int currentWords)
        {
            if (!Running) return false;
            Remaining = Math.Max(0, Remaining - 1);
            if (Remaining > 0) return false;
            Running = false;
            Result = "Sprint done · " + FormatDelta(currentWords - StartWords);
            return true;
        }

        public int WordsDelta(int currentWords) { return currentWords - StartWords; }

        public static string FormatDelta(int delta)
        {
            return (delta >= 0 ? "+" : "") + delta.ToString("N0") + " words";
        }
    }
}