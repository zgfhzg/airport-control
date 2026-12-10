using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AirportFlow
{
    public sealed class TouchOwnership
    {
        private readonly HashSet<int> uiTouches = new HashSet<int>();
        public bool Suppressed { get; private set; }

        public void Begin(int id, bool onUi)
        {
            if (onUi) uiTouches.Add(id);
            else uiTouches.Remove(id);
        }

        public bool CanPinch(int first, int second) =>
            !Suppressed && !uiTouches.Contains(first) && !uiTouches.Contains(second);

        public void End(int id) => uiTouches.Remove(id);
        public void Suppress() => Suppressed = true;

        public void Reset()
        {
            uiTouches.Clear();
            Suppressed = false;
        }
    }

    public sealed class AppActivity
    {
        private bool paused, focused = true;
        public bool Active => !paused && focused;
        public bool AtHome { get; private set; } = true;
        public bool HasRun { get; private set; }

        public void MarkRunStarted() => HasRun = true;
        public void ShowHome() => AtHome = true;
        public void OpenOperation() => AtHome = false;

        // Both callbacks can report the same interruption, in either order.
        public bool SetPaused(bool value)
        {
            bool wasActive = Active;
            paused = value;
            return wasActive && !Active;
        }

        public bool SetFocused(bool value)
        {
            bool wasActive = Active;
            focused = value;
            return wasActive && !Active;
        }
    }

    public sealed class SessionJournal
    {
        private const int MaxSnapshotBytes = 4 * 1024 * 1024;
        private readonly string folder;
        private long sequence;
        private int activeSlot = -1;

        public SessionJournal(string folder) => this.folder = folder;

        private string Slot(int index) => Path.Combine(folder, "session-" + index + ".json");

        public string Load(Func<string, bool> usable)
        {
            string result = null;
            activeSlot = -1;
            sequence = 0;
            for (int index = 0; index < 2; index++)
            {
                try
                {
                    string path = Slot(index);
                    if (new FileInfo(path).Length > MaxSnapshotBytes) continue;
                    string text = File.ReadAllText(path);
                    int split = text.IndexOf('\n');
                    if (split <= 0 || !long.TryParse(text.Substring(0, split), NumberStyles.None, CultureInfo.InvariantCulture, out long revision) ||
                        revision <= sequence || revision == long.MaxValue) continue;
                    string payload = text.Substring(split + 1);
                    if (!usable(payload)) continue;
                    activeSlot = index;
                    sequence = revision;
                    result = payload;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (System.Security.SecurityException) { }
            }
            return result;
        }

        public bool Store(string payload)
        {
            int index = activeSlot == 0 ? 1 : 0;
            string path = Slot(index), staging = path + ".tmp";
            try
            {
                Directory.CreateDirectory(folder);
                byte[] bytes = Encoding.UTF8.GetBytes((sequence + 1).ToString(CultureInfo.InvariantCulture) + "\n" + payload);
                if (bytes.Length > MaxSnapshotBytes) return false;
                using (var stream = new FileStream(staging, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                // Only replace the inactive slot. The latest good save survives a partial write or rename.
                File.Delete(path);
                File.Move(staging, path);
                activeSlot = index;
                sequence++;
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (System.Security.SecurityException) { return false; }
        }
    }
}
