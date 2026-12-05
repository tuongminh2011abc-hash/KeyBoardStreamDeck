using System;
using System.Collections.Generic;

namespace KeyboardStreamDeck
{

    public class LongPressTracker
    {
        private readonly Dictionary<byte, long> _keyDownAt = new();
        private readonly HashSet<byte> _longPressFired = new();
        private readonly object _lock = new();

        public int DefaultThresholdMs { get; set; } = 400;

        public event EventHandler<byte>? LongPressTriggered;

        public void OnKeyDown(byte hidCode)
        {
            lock (_lock)
            {
                _keyDownAt[hidCode] = Environment.TickCount64;
                _longPressFired.Remove(hidCode);
            }
        }

        public bool OnKeyUp(byte hidCode)
        {
            lock (_lock)
            {
                bool wasLongPress = _longPressFired.Contains(hidCode);
                _keyDownAt.Remove(hidCode);
                _longPressFired.Remove(hidCode);
                return !wasLongPress;
            }
        }

        public void CheckPending(Func<byte, int?>? getThresholdForKey = null)
        {
            List<byte> toFire = new();
            long now = Environment.TickCount64;

            lock (_lock)
            {
                foreach (var (hid, downAt) in _keyDownAt)
                {
                    if (_longPressFired.Contains(hid)) continue;

                    int threshold = getThresholdForKey?.Invoke(hid) ?? DefaultThresholdMs;

                    if (now - downAt >= threshold)
                    {
                        _longPressFired.Add(hid);
                        toFire.Add(hid);
                    }
                }
            }

            foreach (var hid in toFire)
                LongPressTriggered?.Invoke(this, hid);
        }
    }
}
