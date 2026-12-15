using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace TrickalFanGame.Frontend
{
    // QoL-3 (docs/plans/active/42): keyboard and gamepad first in every menu and popup. A cursor that only rests
    // over a control when a screen opens, or when a control appears under it, must not take the focus, so hover
    // counts only when the mouse really moves. The rules live here; MenuInputMode feeds them the real input.
    public sealed class MenuInputModeState
    {
        // Pixels the mouse must travel before hover counts. Small enough for any deliberate move, larger than the
        // jitter of a mouse resting on a desk.
        public const float MoveThresholdPixels = 4f;

        // Travel older than this is forgotten, so slow jitter never adds up to the threshold.
        public const float TravelMemorySeconds = 0.3f;

        private float travel;
        private float lastMoveTime = float.NegativeInfinity;
        private int movedFrame = int.MinValue;

        // True after the mouse travelled the threshold since the last keyboard or gamepad input.
        public bool PointerActive { get; private set; }

        public void Reset()
        {
            PointerActive = false;
            travel = 0f;
            lastMoveTime = float.NegativeInfinity;
            movedFrame = int.MinValue;
        }

        // One input update. Keyboard or gamepad input wins over a mouse move in the same frame.
        public void Step(int frame, float time, Vector2 pointerDelta, bool navigationPressed)
        {
            if (navigationPressed)
            {
                PointerActive = false;
                travel = 0f;
                return;
            }

            if (pointerDelta.sqrMagnitude <= 0f) return;
            if (time - lastMoveTime > TravelMemorySeconds) travel = 0f;
            lastMoveTime = time;
            travel += pointerDelta.magnitude;
            if (travel >= MoveThresholdPixels) PointerActive = true;
            if (PointerActive) movedFrame = frame;
        }

        // Hover may take the focus only in a frame the mouse really moved. A pointer enter without a move (a
        // screen opening under a resting cursor, a raycast blocker going away) is ignored.
        public bool HoverMayTakeFocus(int frame) => PointerActive && movedFrame == frame;
    }

    public static class MenuInputMode
    {
        private static readonly MenuInputModeState state = new();

        public static MenuInputModeState State => state;
        public static bool PointerActive => state.PointerActive;
        public static bool HoverMayTakeFocus => state.HoverMayTakeFocus(Time.frameCount);

        // Domain reload is off in this project: reset and subscribe once per Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install()
        {
            state.Reset();
            InputSystem.onAfterUpdate -= OnAfterUpdate;
            InputSystem.onAfterUpdate += OnAfterUpdate;
        }

        private static void OnAfterUpdate()
        {
            InputUpdateType update = InputState.currentUpdateType;
            if (!Application.isPlaying || update == InputUpdateType.Editor || update == InputUpdateType.BeforeRender)
                return;
            Mouse mouse = Mouse.current;
            Vector2 delta = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
            state.Step(Time.frameCount, Time.unscaledTime, delta, NavigationPressed());
        }

        private static bool NavigationPressed()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) return true;
            Gamepad pad = Gamepad.current;
            if (pad == null) return false;
            return pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                   pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
                   pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame ||
                   pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame ||
                   pad.dpad.ReadValue().sqrMagnitude > 0.25f || pad.leftStick.ReadValue().sqrMagnitude > 0.25f;
        }
    }
}
