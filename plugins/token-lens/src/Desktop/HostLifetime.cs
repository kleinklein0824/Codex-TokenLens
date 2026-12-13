using System;

namespace TokenLens
{
    // Closing a window, minimizing or switching chats does not mean the desktop process exited.
    internal sealed class HostLifetime
    {
        bool observed;
        DateTime? absentSince;
        public bool ShouldExit(bool enabled, bool running, DateTime now)
        {
            if (!enabled || running) {
                observed=enabled && running;
                absentSince=null;
                return false;
            }
            if (!observed) return false;
            if (!absentSince.HasValue || now<absentSince.Value) absentSince=now;
            return (now-absentSince.Value).TotalSeconds>=6;
        }
    }
}
