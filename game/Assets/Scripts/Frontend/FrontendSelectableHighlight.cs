using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    // Hover and keyboard-focus outlines for sliders, toggles and dropdowns (docs/16 §4). Buttons use
    // FrontendStartButton, which does the same for its own borders. Keyboard first (QoL-3): the hover ring shows
    // only once the mouse really moves (MenuInputMode), and keyboard or gamepad input clears it.
    [RequireComponent(typeof(Selectable))]
    public sealed class FrontendSelectableHighlight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        [SerializeField] private GameObject hoverBorder;
        [SerializeField] private GameObject focusBorder;
        private Selectable selectable;
        private bool hovered;
        private bool hoverLive;
        private bool focused;

        public GameObject HoverBorder => hoverBorder;
        public GameObject FocusBorder => focusBorder;

        public void ConfigureBorders(GameObject hover, GameObject focus)
        {
            hoverBorder = hover;
            focusBorder = focus;
            Refresh();
        }

        private void Awake() => selectable = GetComponent<Selectable>();

        private void OnEnable()
        {
            focused = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            Refresh();
        }

        private void OnDisable()
        {
            hovered = hoverLive = focused = false;
            Refresh();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            hoverLive = MenuInputMode.HoverMayTakeFocus;
            Refresh();
        }

        public void OnPointerExit(PointerEventData eventData) { hovered = hoverLive = false; Refresh(); }

        private void Update()
        {
            bool live = hoverLive ? MenuInputMode.PointerActive : hovered && MenuInputMode.HoverMayTakeFocus;
            if (live == hoverLive) return;
            hoverLive = live;
            Refresh();
        }
        public void OnSelect(BaseEventData eventData) { focused = true; Refresh(); }
        public void OnDeselect(BaseEventData eventData) { focused = false; Refresh(); }

        private void Refresh()
        {
            if (selectable == null) selectable = GetComponent<Selectable>();
            bool interactable = selectable != null && selectable.IsInteractable();
            if (hoverBorder != null) hoverBorder.SetActive(hoverLive && interactable);
            if (focusBorder != null) focusBorder.SetActive(focused && interactable);
        }
    }
}
