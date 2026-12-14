using TMPro;
using TrickalFanGame.Run;
using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    public sealed class DifficultyBadge : MonoBehaviour
    {
        private RunSession session;
        private DifficultyDefinition shown;
        private TMP_Text label;

        public static void Show(Transform parent, TMP_FontAsset font, RunSession run, DifficultyDefinition result = null)
        {
            var badge = parent.GetComponentInChildren<DifficultyBadge>(true);
            if (badge == null)
            {
                var rect = DifficultyUI.Rect(parent, "DifficultyBadge", 0, 0, 158, 40);
                rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
                rect.anchoredPosition = new Vector2(-100, 32);
                badge = rect.gameObject.AddComponent<DifficultyBadge>();
                DifficultyUI.Fill(rect, new Color(.18f, .1f, .27f, .9f));
                badge.label = DifficultyUI.Text(rect, font, "", 0, 0, 150, 38, 21, Color.white);
            }
            badge.session = run;
            badge.Render(run != null ? run.Difficulty : result);
        }

        private void Update()
        {
            if (session != null && session.Difficulty != shown) Render(session.Difficulty);
        }

        private void Render(DifficultyDefinition value)
        {
            shown = value;
            label.text = "난이도  " + value.displayName;
        }
    }

    internal static class DifficultyUI
    {
        internal static readonly Color Ink = new(.345f, .227f, .282f);
        internal static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        internal static Image Fill(RectTransform rect, Color color, Sprite sprite = null)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static TMP_Text Text(Transform parent, TMP_FontAsset font, string value, float x, float y,
            float w, float h, float size, Color color)
        {
            var text = Rect(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        internal static Button Clickable(Image image)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }
    }
}
