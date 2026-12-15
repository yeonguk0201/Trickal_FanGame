using System;
using System.Reflection;
using TrickalFanGame.Frontend;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // QoL-3 (docs/plans/active/42): keyboard and gamepad first in every menu. A cursor resting where a screen opens
    // must not take the focus or grow a control, a real mouse move lets hover take the focus, and keyboard or
    // gamepad input takes it back until the mouse moves again. Checks the shared rules (MenuInputModeState) and
    // MenuPopEffect, the hover-select path used by the menu buttons, and the hover rings of the settings controls
    // (FrontendSelectableHighlight) and bordered buttons (FrontendStartButton).
    public static class QoL3KeyboardFirstFocusVerification
    {
        [MenuItem("Trickal Fan Game/Beta/Verify QoL-3 Keyboard First Focus")]
        public static void Verify()
        {
            VerifyRules();
            VerifyMenuPopEffect();
            VerifyHoverRings();
            Debug.Log("QoL-3 verification passed: a resting cursor or jitter below the threshold neither takes the " +
                      "focus, grows a control nor shows a hover ring, a real mouse move lets hover take the focus, and keyboard or gamepad " +
                      "input takes it back until the mouse moves again.");
        }

        private static void VerifyRules()
        {
            var state = new MenuInputModeState();
            Assert(!state.PointerActive && !state.HoverMayTakeFocus(1),
                "A screen must start keyboard first: hover may not take the focus before the mouse moves.");

            state.Step(1, 0f, Vector2.zero, false);
            Assert(!state.HoverMayTakeFocus(1), "A resting cursor (no move) must not let hover take the focus.");

            state.Step(2, 0.01f, new Vector2(1f, 0f), false);
            state.Step(3, 0.02f, new Vector2(0f, 1f), false);
            Assert(!state.PointerActive && !state.HoverMayTakeFocus(3),
                "Jitter below the threshold must not let hover take the focus.");

            state.Step(4, 1f, new Vector2(1f, 1f), false);
            state.Step(5, 2f, new Vector2(1f, 1f), false);
            state.Step(6, 3f, new Vector2(1f, 1f), false);
            Assert(!state.PointerActive, "Slow jitter spread over seconds must not add up to the threshold.");

            state.Step(7, 3.01f, new Vector2(MenuInputModeState.MoveThresholdPixels + 1f, 0f), false);
            Assert(state.PointerActive && state.HoverMayTakeFocus(7),
                "A real mouse move must let hover take the focus in that frame.");
            Assert(!state.HoverMayTakeFocus(8),
                "A pointer enter in a later frame without a move (a screen opening under the cursor) must not take " +
                "the focus even after the mouse was used.");

            state.Step(9, 3.1f, new Vector2(1f, 0f), false);
            Assert(state.HoverMayTakeFocus(9), "Once the mouse is in use, every moving frame lets hover take the focus.");

            state.Step(10, 3.2f, Vector2.zero, true);
            Assert(!state.PointerActive && !state.HoverMayTakeFocus(10),
                "Keyboard or gamepad input must take the focus back from the mouse.");
            state.Step(11, 3.21f, new Vector2(1f, 0f), false);
            Assert(!state.HoverMayTakeFocus(11),
                "After keyboard input, a move below the threshold must not hand the focus back to the mouse.");
            state.Step(12, 3.22f, new Vector2(MenuInputModeState.MoveThresholdPixels, 0f), false);
            Assert(state.HoverMayTakeFocus(12), "After keyboard input, a real mouse move must hand the focus back.");

            state.Step(13, 3.3f, new Vector2(20f, 0f), true);
            Assert(!state.PointerActive && !state.HoverMayTakeFocus(13),
                "Keyboard input in the same frame as a mouse move must win.");
        }

        private static void VerifyMenuPopEffect()
        {
            MenuInputModeState shared = MenuInputMode.State;
            EventSystem previousCurrent = EventSystem.current;
            GameObject root = new("QoL-3 Root");
            EventSystem events = null;
            try
            {
                events = new GameObject("QoL-3 EventSystem").AddComponent<EventSystem>();
                events.transform.SetParent(root.transform);
                // OnEnable does not run in Edit Mode, and EventSystem.current only accepts a registered system.
                InvokeLifecycle(events, "OnEnable");
                EventSystem.current = events;
                Assert(EventSystem.current == events, "The test EventSystem must become current.");
                MenuPopEffect keyboardPop = CreateButton(root.transform, "QoL-3 Keyboard Button");
                MenuPopEffect hoveredPop = CreateButton(root.transform, "QoL-3 Hovered Button");
                events.SetSelectedGameObject(keyboardPop.gameObject);
                var pointer = new PointerEventData(events);
                int frame = Time.frameCount;

                // The screen opens with the cursor resting on the second button.
                shared.Reset();
                hoveredPop.OnPointerEnter(pointer);
                Tick(hoveredPop);
                Assert(events.currentSelectedGameObject == keyboardPop.gameObject && !IsHoverLive(hoveredPop),
                    "A cursor resting on a control when the screen opens must neither take the focus nor grow it.");

                // The mouse really moves while still on it: hover takes the focus, so only one control grows.
                shared.Step(frame, 10f, new Vector2(MenuInputModeState.MoveThresholdPixels + 2f, 0f), false);
                Tick(hoveredPop);
                Assert(events.currentSelectedGameObject == hoveredPop.gameObject && IsHoverLive(hoveredPop),
                    "A real mouse move over the control must take the focus from the keyboard's control. " +
                    $"selected={Name(events.currentSelectedGameObject)}, live={IsHoverLive(hoveredPop)}.");

                // Keyboard navigation moves the focus back: the hovered control stops growing.
                shared.Step(frame, 10.1f, Vector2.zero, true);
                events.SetSelectedGameObject(keyboardPop.gameObject);
                Tick(hoveredPop);
                Assert(events.currentSelectedGameObject == keyboardPop.gameObject && !IsHoverLive(hoveredPop),
                    "Keyboard input must take the focus back and drop the hovered control's growth.");

                // A pointer enter without a move (a popup closing under the cursor) keeps the keyboard's focus.
                hoveredPop.OnPointerExit(pointer);
                hoveredPop.OnPointerEnter(pointer);
                Assert(events.currentSelectedGameObject == keyboardPop.gameObject,
                    "A pointer enter without a mouse move must not take the keyboard's focus.");
            }
            finally
            {
                shared.Reset();
                if (events != null) InvokeLifecycle(events, "OnDisable");
                if (previousCurrent != null) EventSystem.current = previousCurrent;
                Object.DestroyImmediate(root);
            }
        }

        private static void VerifyHoverRings()
        {
            MenuInputModeState shared = MenuInputMode.State;
            GameObject root = new("QoL-3 Ring Root");
            try
            {
                GameObject slider = new("QoL-3 Slider", typeof(RectTransform), typeof(Slider));
                slider.transform.SetParent(root.transform);
                FrontendSelectableHighlight highlight = slider.AddComponent<FrontendSelectableHighlight>();
                GameObject sliderHover = Child(slider.transform, "HoverBorder");
                highlight.ConfigureBorders(sliderHover, Child(slider.transform, "FocusBorder"));
                CheckRing("settings slider", sliderHover, () => highlight.OnPointerEnter(null),
                    () => highlight.OnPointerExit(null), () => Invoke(highlight, "Update"));

                GameObject start = new("QoL-3 Start Button", typeof(RectTransform), typeof(Image));
                start.transform.SetParent(root.transform);
                FrontendStartButton button = start.AddComponent<FrontendStartButton>();
                GameObject startHover = Child(start.transform, "HoverBorder");
                button.ConfigureBorders(startHover, Child(start.transform, "FocusBorder"));
                var pointer = new PointerEventData(null);
                CheckRing("start button", startHover, () => button.OnPointerEnter(pointer),
                    () => button.OnPointerExit(pointer), () => Invoke(button, "Update"));
            }
            finally
            {
                shared.Reset();
                Object.DestroyImmediate(root);
            }
        }

        private static void CheckRing(string label, GameObject ring, Action enter, Action exit, Action tick)
        {
            MenuInputModeState shared = MenuInputMode.State;
            int frame = Time.frameCount;
            shared.Reset();
            enter();
            tick();
            Assert(!ring.activeSelf, $"A cursor resting on the {label} when the screen opens must not show its hover ring.");

            shared.Step(frame, 20f, new Vector2(MenuInputModeState.MoveThresholdPixels + 2f, 0f), false);
            tick();
            Assert(ring.activeSelf, $"A real mouse move over the {label} must show its hover ring.");

            shared.Step(frame, 20.1f, Vector2.zero, true);
            tick();
            Assert(!ring.activeSelf, $"Keyboard input must clear the {label}'s hover ring.");

            exit();
            shared.Step(frame, 20.2f, new Vector2(MenuInputModeState.MoveThresholdPixels + 2f, 0f), false);
            enter();
            Assert(ring.activeSelf, $"Moving the mouse onto the {label} must show its hover ring at once.");
            exit();
            Assert(!ring.activeSelf, $"Leaving the {label} must hide its hover ring.");
        }

        private static GameObject Child(Transform parent, string name)
        {
            GameObject child = new(name, typeof(RectTransform));
            child.transform.SetParent(parent);
            child.SetActive(false);
            return child;
        }

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(target, null);

        private static MenuPopEffect CreateButton(Transform parent, string name)
        {
            GameObject button = new(name, typeof(RectTransform), typeof(Image), typeof(Button));
            button.transform.SetParent(parent);
            MenuPopEffect pop = button.AddComponent<MenuPopEffect>();
            // Awake does not run in Edit Mode.
            SetField(pop, "selectable", button.GetComponent<Button>());
            return pop;
        }

        private static void InvokeLifecycle(EventSystem events, string method) =>
            typeof(EventSystem).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                ?.Invoke(events, null);

        private static string Name(GameObject target) => target != null ? target.name : "null";

        private static void Tick(MenuPopEffect pop) =>
            typeof(MenuPopEffect).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(pop, null);

        private static bool IsHoverLive(MenuPopEffect pop) => (bool)GetField(pop, "hoverLive").GetValue(pop);

        private static void SetField(object target, string name, object value) =>
            GetField(target, name).SetValue(target, value);

        private static FieldInfo GetField(object target, string name) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) ??
            throw new InvalidOperationException($"QoL-3: {target.GetType().Name}.{name} is missing.");

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("QoL-3 verification failed: " + message);
        }
    }
}
