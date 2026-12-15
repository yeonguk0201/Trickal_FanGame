using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    // Keyboard first (QoL-3): the hover border shows only once the mouse really moves (MenuInputMode), and
    // keyboard or gamepad input clears it.
    public sealed class FrontendStartButton : Button
    {
        [SerializeField] private GameObject hoverBorder;
        [SerializeField] private GameObject focusBorder;
        private bool hovered;
        private bool hoverLive;
        private bool focused;

        public void ConfigureBorders(GameObject hover, GameObject focus)
        {
            if (hoverBorder != null && hoverBorder != hover) hoverBorder.SetActive(false);
            if (focusBorder != null && focusBorder != focus) focusBorder.SetActive(false);
            hoverBorder = hover;
            focusBorder = focus;
            RefreshBorders();
        }

        public override void OnPointerEnter(PointerEventData data)
        {
            base.OnPointerEnter(data);
            hovered = true;
            hoverLive = MenuInputMode.HoverMayTakeFocus;
            RefreshBorders();
        }

        public override void OnPointerExit(PointerEventData data)
        { base.OnPointerExit(data); hovered = hoverLive = false; RefreshBorders(); }
        public override void OnSelect(BaseEventData data)
        { base.OnSelect(data); focused = true; RefreshBorders(); }
        public override void OnDeselect(BaseEventData data)
        { base.OnDeselect(data); focused = false; RefreshBorders(); }
        protected override void OnDisable()
        { base.OnDisable(); hovered = hoverLive = focused = false; RefreshBorders(); }

        private void Update()
        {
            bool live = hoverLive ? MenuInputMode.PointerActive : hovered && MenuInputMode.HoverMayTakeFocus;
            if (live == hoverLive) return;
            hoverLive = live;
            RefreshBorders();
        }

        private void RefreshBorders()
        {
            if (hoverBorder != null) hoverBorder.SetActive(hoverLive && IsInteractable());
            if (focusBorder != null) focusBorder.SetActive(focused && IsInteractable());
        }
    }
}
