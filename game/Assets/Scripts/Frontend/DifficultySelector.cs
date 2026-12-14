using System.Collections;
using TMPro;
using TrickalFanGame.Run;
using UnityEngine;
using UnityEngine.UI;
using static TrickalFanGame.Frontend.DifficultyUI;

namespace TrickalFanGame.Frontend
{
    public sealed class DifficultySelector : MonoBehaviour
    {
        private readonly RectTransform[] slots = new RectTransform[3];
        private readonly CanvasGroup[] groups = new CanvasGroup[3];
        private readonly Image[] rims = new Image[3];
        private readonly GameObject[] checks = new GameObject[3];
        private readonly ShopHoverTarget[] hover = new ShopHoverTarget[3];
        private readonly Sprite[] pills = new Sprite[3];
        private GameObject caption;
        private TMP_Text tip;
        private bool moving;
        public int Selected { get; private set; }

        public void Build(TMP_FontAsset font, Sprite secondary, Image ribbon)
        {
            caption = Rect(transform, "DifficultyTitle", 0, 166, 222, 51).gameObject;
            Fill((RectTransform)caption.transform, ribbon.color, ribbon.sprite).type = ribbon.type;
            Text(caption.transform, font, "난이도", 0, 0, 180, 42, 29, Color.white);
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var data = RunDifficulty.Get(i);
                var slot = slots[i] = Rect(transform, data.id, 0, 0, 236, 86);
                groups[i] = slot.gameObject.AddComponent<CanvasGroup>();
                var face = Rect(slot, "Portrait", 0, 84, 210, 118).gameObject.AddComponent<RawImage>();
                face.texture = data.portrait;
                face.raycastTarget = false;

                // Every part of the button, including the outer rim, draws above the portrait.
                var rim = Rect(slot, "Selection", 0, 0, 246, 96);
                rims[i] = Fill(rim, new Color(1, .98f, .83f), secondary);
                pills[i] = Pill(i);
                var surface = Fill(Rect(slot, "Button", 0, 0, 236, 86), Color.white, pills[i]);
                var button = Clickable(surface);
                button.onClick.AddListener(() => Choose(index));
                hover[i] = button.gameObject.AddComponent<ShopHoverTarget>();
                hover[i].Entered += ShowTip;
                hover[i].Exited += HideTip;
                var check = Rect(slot, "Check", -70, 0, 38, 30).gameObject.AddComponent<RawImage>();
                check.texture = Resources.Load<Texture2D>("Difficulty/check");
                check.raycastTarget = false;
                checks[i] = check.gameObject;
                Text(slot, font, data.displayName, 0, 0, 128, 70, 38,
                    i == 2 ? Color.white : i == 0 ? new Color(.44f,.25f,.04f) : new Color(.2f,.32f,.08f));
            }
            var box = Rect(transform, "DifficultyTip", 0, 190, 578, 91);
            Fill(box, new Color(.58f, .45f, .65f, .98f), ribbon.sprite).type = ribbon.type;
            tip = Text(box, font, "", 0, 0, 550, 83, 24, Color.white);
        }

        public void Refresh()
        {
            StopAllCoroutines();
            moving = false;
            Selected = RunDifficulty.Selected;
            Layout(Selected, 1f);
            HideTip(null);
        }

        private void ShowTip(ShopHoverTarget target)
        {
            if (moving || target != hover[Selected]) return;
            caption.SetActive(false);
            tip.text = RunDifficulty.Get(Selected).description;
            tip.transform.parent.gameObject.SetActive(true);
        }

        private void HideTip(ShopHoverTarget target)
        {
            if (target != null && target != hover[Selected]) return;
            caption.SetActive(true);
            tip.transform.parent.gameObject.SetActive(false);
        }

        public void Choose(int index)
        {
            if (moving || index == Selected) return;
            int from = Selected;
            Selected = index;
            RunDifficulty.Selected = index;
            HideTip(null);
            StartCoroutine(Slide(from));
        }

        private IEnumerator Slide(int from)
        {
            moving = true;
            for (float time = 0; time < .37f; time += Time.unscaledDeltaTime)
            {
                Layout(from, Mathf.SmoothStep(0, 1, time / .37f));
                yield return null;
            }
            Layout(Selected, 1f);
            moving = false;
            if (hover[Selected].IsHovered) ShowTip(hover[Selected]);
        }

        private void Layout(int from, float t)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                int a = (i - from + 4) % 3 - 1;
                int b = (i - Selected + 4) % 3 - 1;
                bool wrap = Mathf.Abs(a - b) == 2;
                float fade = wrap ? Mathf.Abs(2 * t - 1) : 1;
                float x = wrap ? (t < .5f ? a : b) * (238 + 68 * (1 - fade)) : Mathf.Lerp(a, b, t) * 238;
                float side = Mathf.Lerp(Mathf.Abs(a), Mathf.Abs(b), t);
                slots[i].anchoredPosition = new Vector2(x, 0);
                slots[i].localScale = Vector3.one * (1 - .19f * side);
                groups[i].alpha = (1 - .15f * side) * fade;
                rims[i].enabled = b == 0;
                checks[i].SetActive(b == 0);
            }
        }

        // A fixed-size glossy capsule with concentric gold and cream edges, as in the HTML preview.
        private static Sprite Pill(int index)
        {
            var top = new[] { new Color32(255,247,153,255), new Color32(220,250,115,255), new Color32(255,151,130,255) };
            var bottom = new[] { new Color32(255,190,51,255), new Color32(134,196,40,255), new Color32(223,52,63,255) };
            var texture = new Texture2D(472, 172, TextureFormat.RGBA32, true);
            var pixels = new Color32[472 * 172];
            for (int y = 0; y < 172; y++)
            for (int x = 0; x < 472; x++)
            {
                float dx = Mathf.Max(0, Mathf.Abs(x - 235.5f) - 150);
                float edge = 86 - new Vector2(dx, y - 85.5f).magnitude;
                Color c = edge < 6 ? new Color32(166,90,49,255) : edge < 13 ? new Color32(255,227,146,255) :
                    edge < 18 ? new Color32(255,246,217,255) : Color.Lerp(bottom[index], top[index], y / 171f);
                if (edge > 22 && y > 85) c = Color.Lerp(c, Color.white, (y - 85) / 140f);
                c.a = Mathf.Clamp01(edge);
                pixels[y * 472 + x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return Sprite.Create(texture, new Rect(0, 0, 472, 172), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
        }

        private void OnDestroy()
        {
            foreach (var pill in pills)
            {
                if (pill == null) continue;
                if (Application.isPlaying) { Destroy(pill.texture); Destroy(pill); }
                else { DestroyImmediate(pill.texture); DestroyImmediate(pill); }
            }
        }
    }
}
