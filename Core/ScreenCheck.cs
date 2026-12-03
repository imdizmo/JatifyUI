using UnityEngine;

namespace Jatify.UI
{
    // Fullscreen-window at a size that isn't the screen's (a saved window size: 1920 x 1014 on a 1080 screen) shows black bars, and
    // Unity on Linux reads the mouse as if they weren't there: every click lands below the cursor. Not ours to change (the player's
    // setting): said once a session, a few seconds into the world, and in the log.
    internal static class ScreenCheck
    {
        private static bool _done; private static float _at = -1f;
        // The desktop moved the window to another monitor (KDE's shortcut, a window rule): Unity on Linux doesn't notice, still
        // believes it is on the first one, and reads the mouse a whole monitor off, so nothing can be clicked (user). A click
        // that lands outside the game's own screen while it has the focus is the proof; Unity then places the window on another
        // monitor itself, after which it knows where it is. With more than two monitors that may not be the one it was on:
        // the display layout gives no positions to pick by.
        private static int _moves;
        private static float _movedAt = -10f; private static readonly System.Collections.Generic.List<DisplayInfo> _displays = new System.Collections.Generic.List<DisplayInfo>();
        internal static bool Outside(Vector2 p, int w, int h) => p.x < -2f || p.y < -2f || p.x > w + 2f || p.y > h + 2f;
        private static void Moved()
        {
            // Linux only (the fault is Unity's there), and three times a session at most: a window rule that pins the window
            // would otherwise have every outside click move it again
            if (Application.platform != RuntimePlatform.LinuxPlayer || _moves >= 3) return;
            if (!Input.GetMouseButtonDown(0) || !Application.isFocused || Time.unscaledTime - _movedAt < 5f || !Outside(Input.mousePosition, Screen.width, Screen.height)) return;
            _movedAt = Time.unscaledTime; Screen.GetDisplayLayout(_displays); if (_displays.Count < 2) return;
            var now = Screen.mainWindowDisplayInfo; int i = _displays.FindIndex(d => d.name == now.name); var to = _displays[(i + 1) % _displays.Count];
            Log.Warn($"a click at {Input.mousePosition} outside the {Screen.width}x{Screen.height} screen: the window was moved to another monitor; placing it on {to.name}");
            _moves++; Screen.MoveMainWindowTo(to, Vector2Int.zero);
        }

        internal static void Tick()
        {
            Moved();
            if (_done || Player.m_localPlayer == null || MessageHud.instance == null) { if (Player.m_localPlayer == null) _at = -1f; return; }
            if (_at < 0f) { _at = Time.unscaledTime + 5f; return; }
            if (Time.unscaledTime < _at) return;
            _done = true;
            var d = Screen.mainWindowDisplayInfo; var say = Problem(Screen.fullScreenMode, Screen.width, Screen.height, d.width, d.height); if (say == null) return;
            Log.Warn(say);
            MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, say);
        }


        // what to tell the player, or null: only fullscreen-window of another shape than the screen
        internal static string Problem(FullScreenMode mode, int w, int h, int dw, int dh)
        {
            if (mode != FullScreenMode.FullScreenWindow || dw <= 0 || dh <= 0 || w <= 0 || h <= 0) return null;
            if (Mathf.Abs((float)w / h - (float)dw / dh) < 0.01f) return null;   // same shape: scaled, no bars
            return $"The game runs at {w}x{h} on a {dw}x{dh} screen, so clicks can land off the cursor. Set the resolution to {dw}x{dh} in Settings > Graphics.";
        }
    }
}
