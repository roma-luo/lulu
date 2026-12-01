using UnityEngine;
using UnityEngine.InputSystem;

namespace Lulu
{
    /// <summary>
    /// Keyboard and mouse only (narrative 0.3). Every script reads input from here, never from devices.
    /// Polled once per frame by LuluInputDriver before anything else runs.
    /// </summary>
    public static class LuluInput
    {
        public static Vector2 Move;
        public static Vector2 Look;          // mouse delta, sensitivity and invert applied
        public static Vector2 RawMouseDelta; // mouse delta, sensitivity applied, never inverted (calibration)
        public static bool Jog;
        public static bool RmbHeld, RmbDown, RmbUp;
        public static bool LmbHeld, LmbDown, LmbUp;
        public static bool ForwardDown;      // W edge, for the climb
        public static bool ForwardHeld;
        public static bool TabDown, EscDown;
        public static bool AnyKeyDown;

        /// <summary>While true, gameplay reads nothing (the first 6 s of the silence, cutscene beats).</summary>
        public static bool Blocked;

        public static float Sensitivity = 1f;
        public static bool InvertY;

        // debug keys for the prototype lab, never used in the game itself
        public static int NumberDown; // 1..9, 0 when none
        public static bool F1Down, F2Down, F3Down, F4Down;

        public static void Poll()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            Move = Vector2.zero; Look = Vector2.zero; RawMouseDelta = Vector2.zero;
            Jog = RmbHeld = RmbDown = RmbUp = LmbHeld = LmbDown = LmbUp = false;
            ForwardDown = ForwardHeld = TabDown = EscDown = AnyKeyDown = false;
            NumberDown = 0; F1Down = F2Down = F3Down = F4Down = false;

            if (kb != null)
            {
                float x = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0);
                float y = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0);
                Move = new Vector2(x, y);
                if (Move.sqrMagnitude > 1f) Move.Normalize();
                Jog = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                ForwardDown = kb.wKey.wasPressedThisFrame;
                ForwardHeld = kb.wKey.isPressed;
                TabDown = kb.tabKey.wasPressedThisFrame;
                EscDown = kb.escapeKey.wasPressedThisFrame;
                AnyKeyDown = kb.anyKey.wasPressedThisFrame;
                if (kb.digit1Key.wasPressedThisFrame) NumberDown = 1;
                else if (kb.digit2Key.wasPressedThisFrame) NumberDown = 2;
                else if (kb.digit3Key.wasPressedThisFrame) NumberDown = 3;
                else if (kb.digit4Key.wasPressedThisFrame) NumberDown = 4;
                else if (kb.digit5Key.wasPressedThisFrame) NumberDown = 5;
                else if (kb.digit6Key.wasPressedThisFrame) NumberDown = 6;
                else if (kb.digit7Key.wasPressedThisFrame) NumberDown = 7;
                else if (kb.digit8Key.wasPressedThisFrame) NumberDown = 8;
                else if (kb.digit9Key.wasPressedThisFrame) NumberDown = 9;
                F1Down = kb.f1Key.wasPressedThisFrame;
                F2Down = kb.f2Key.wasPressedThisFrame;
                F3Down = kb.f3Key.wasPressedThisFrame;
                F4Down = kb.f4Key.wasPressedThisFrame;
            }
            if (mouse != null)
            {
                // ignore the jump a locked cursor can report when the window gains focus
                Vector2 d = Vector2.ClampMagnitude(mouse.delta.ReadValue(), 160f) * 0.1f * Sensitivity;
                RawMouseDelta = d;
                Look = new Vector2(d.x, InvertY ? -d.y : d.y);
                RmbHeld = mouse.rightButton.isPressed;
                RmbDown = mouse.rightButton.wasPressedThisFrame;
                RmbUp = mouse.rightButton.wasReleasedThisFrame;
                LmbHeld = mouse.leftButton.isPressed;
                LmbDown = mouse.leftButton.wasPressedThisFrame;
                LmbUp = mouse.leftButton.wasReleasedThisFrame;
                if (RmbDown || LmbDown) AnyKeyDown = true;
            }

            // test tools only (CamShots): a scripted mouse, applied after the devices so it wins the frame
            if (TestLookOn) Look = TestLook;
            if (TestRmbHeld) { RmbHeld = true; if (!testRmbWas) { RmbDown = true; AnyKeyDown = true; } }
            else if (testRmbWas) RmbUp = true;
            testRmbWas = TestRmbHeld;
            if (TestLmbDown) { LmbDown = LmbHeld = true; TestLmbDown = false; }
        }

        /// <summary>Test only (CamShots): while TestLookOn, Look is TestLook (in Look's units: the camera turns
        /// TestLook x LuluCamera.orbitSpeed degrees this frame), whatever the mouse does. Set it before the poll
        /// (DefaultExecutionOrder below -1000).</summary>
        public static bool TestLookOn;
        public static Vector2 TestLook;
        /// <summary>Test only: the right button held (RmbDown on the first frame, RmbUp on the first frame after).</summary>
        public static bool TestRmbHeld;
        static bool testRmbWas;
        /// <summary>Test only: one left click on the next poll.</summary>
        public static bool TestLmbDown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTest() { TestLookOn = false; TestLook = Vector2.zero; TestRmbHeld = testRmbWas = TestLmbDown = false; }

        /// <summary>Gameplay view of the input: zero while blocked or paused.</summary>
        public static bool Live => !Blocked && !Game.Paused;
    }

    [DefaultExecutionOrder(-1000)]
    public class LuluInputDriver : MonoBehaviour
    {
        void Update() { LuluInput.Poll(); }
    }
}
