using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TrickalFanGame.Frontend.DifficultyUI;

namespace TrickalFanGame.Frontend
{
    // Built from Menu-3's serialized art so both the current scene and a rebuilt scene use the same controls.
    public sealed class CharacterRunOptions
    {
        private readonly FrontendCharacterSelectionView view;
        private readonly DifficultySelector selector;
        private readonly FrontendSkillUpgradeView upgrade;
        private readonly Button open;
        private readonly TMP_FontAsset font;
        private readonly Sprite secondary;
        private readonly Image[] icons = new Image[2];
        private readonly RectTransform details;
        private readonly RectTransform pedestal;
        private readonly RectTransform preview;

        public CharacterRunOptions(FrontendCharacterSelectionView selection)
        {
            view = selection;
            font = view.StatusText.font;
            secondary = view.transform.Find("StatusPill").GetComponent<Image>().sprite;
            pedestal = (RectTransform)view.transform.Find("Pedestal");
            preview = view.DetailsView.PreviewImage.rectTransform;
            details = (RectTransform)view.DetailsView.transform;
            selector = Rect(view.transform, "DifficultySelector", 0, -333, 730, 100)
                .gameObject.AddComponent<DifficultySelector>();
            selector.Build(font, secondary, view.transform.Find("RosterRibbon").GetComponent<Image>());
            open = Action(details, "스킬 보기", 0, -335, 312, 84);
            open.onClick.AddListener(OpenUpgrade);

            var sheet = Rect(view.transform, "InlineSkillUpgrade", 648, -17, 557, 968);
            sheet.gameObject.SetActive(false);
            var paper = details.GetComponent<Image>();
            Fill(sheet, Color.white, paper.sprite).type = paper.type;
            Fill(Rect(sheet, "Medal", 210, 404, 54, 53), Color.white, details.Find("Medal").GetComponent<Image>().sprite);
            upgrade = sheet.gameObject.AddComponent<FrontendSkillUpgradeView>();
            var title = Label(sheet, "", 0, 401, 390, 60, 40);
            var level = Label(sheet, "", -188, 347, 100, 34, 23);
            var xp = Label(sheet, "", 132, 347, 166, 34, 20);
            var ribbon = view.transform.Find("RosterRibbon").GetComponent<Image>();
            var track = Rect(sheet, "Experience", -48, 347, 188, 20);
            Fill(track, Color.white, ribbon.sprite).type = ribbon.type;
            var fill = Fill(Rect(track, "Progress", 0, 0, 188, 20), ribbon.color, ribbon.sprite);
            fill.type = ribbon.type;
            fill.rectTransform.anchorMin = fill.rectTransform.anchorMax = fill.rectTransform.pivot = new Vector2(0, .5f);
            fill.rectTransform.anchoredPosition = Vector2.zero;
            var points = Label(sheet, "", -20, 295, 206, 48, 25);
            var amount = Text(sheet, font, "", 68, 295, 60, 48, 34, new Color(1f, .84f, .27f));
            amount.outlineColor = new Color(.42f, .21f, .09f);
            amount.outlineWidth = .25f;
            amount.fontMaterial.EnableKeyword("OUTLINE_ON");
            var low = Card(sheet, 0, 110);
            var high = Card(sheet, 1, -192);
            // Keep equal space above and below the button, measured to the inner paper trim.
            float innerBottom = sheet.rect.yMin + 27;
            float lastCardBottom = high.rect.anchoredPosition.y + high.rect.rect.yMin;
            var back = Action(sheet, "캐릭터 정보", 0, (lastCardBottom + innerBottom) / 2, 308, 74);
            var status = Label(sheet, "", -648, 279, 530, 40, 21);
            status.color = Color.white;
            upgrade.Configure(title, level, xp, points, low.level, low.effect, low.button,
                high.level, high.effect, high.button, status, null, back);
            upgrade.ConfigurePresentation(null, null, null, low.name, high.name, low.description, high.description);
            upgrade.ConfigureInline(fill, amount, low.stats, high.stats);
            upgrade.OnBackRequested += CloseUpgrade;
        }

        public void Show(bool start)
        {
            CloseUpgrade();
            selector.gameObject.SetActive(start);
            open.gameObject.SetActive(start);
            if (start) selector.Refresh();
            preview.anchoredPosition = new Vector2(0, start ? 89 : 20);
            preview.sizeDelta = Vector2.one * (start ? 488 : 500);
            pedestal.anchoredPosition = new Vector2(0, start ? -160 : -238);
            pedestal.sizeDelta = start ? new Vector2(460, 215) : new Vector2(500, 234);
            float offset = start ? 55 : 0;
            float delta = 728 + offset * 2 - details.sizeDelta.y;
            details.sizeDelta = new Vector2(480, 728 + offset * 2);
            details.anchoredPosition = new Vector2(640, -30 - offset);
            foreach (RectTransform child in details)
                if (child != open.transform) child.anchoredPosition += Vector2.up * delta * .5f;
            var status = new Vector2(0, start ? -509 : -378);
            view.StatusText.rectTransform.anchoredPosition = status;
            ((RectTransform)view.transform.Find("StatusPill")).anchoredPosition = status;
        }

        private void OpenUpgrade()
        {
            var character = view.SelectedCharacter;
            if (character == null) return;
            details.gameObject.SetActive(false);
            icons[0].sprite = character.LowGradeSkillIcon;
            icons[1].sprite = character.HighGradeSkillIcon;
            upgrade.Show(character);
        }

        public void CloseUpgrade()
        {
            if (!upgrade.gameObject.activeSelf) return;
            upgrade.Hide();
            details.gameObject.SetActive(true);
            if (view.ConfirmButton.interactable) view.ConfirmButton.Select();
        }

        private (RectTransform rect, TMP_Text name, TMP_Text description, TMP_Text stats,
            TMP_Text level, TMP_Text effect, Button button) Card(Transform sheet, int i, float y)
        {
            var card = Rect(sheet, i == 0 ? "LowGrade" : "HighGrade", 0, y, 476, 285);
            var frame = details.Find(i == 0 ? "LowGradeSkillTile" : "HighGradeSkillTile").GetComponent<Image>();
            var material = frame.GetComponentInChildren<RoundedClip>(true).GetComponent<Image>().material;
            var border = new Color(.93f, .72f, .52f);
            var accent = new Color(.51f, .31f, .43f);
            void Rounded(RectTransform rect, Color color, float radius)
            {
                Fill(rect, color).material = material;
                rect.gameObject.AddComponent<RoundedClip>().Configure(rect.sizeDelta, radius);
            }
            Rounded(card, border, 31);
            Rounded(Rect(card, "Paper", 0, 0, 470, 279), new Color(1, .965f, .91f), 28);
            Fill(Rect(card, "Frame", -177, 87, 80, 80), Color.white, frame.sprite);
            icons[i] = Fill(Rect(card, "Icon", -177, 87, 68, 68), Color.white);
            icons[i].material = material;
            icons[i].gameObject.AddComponent<RoundedClip>().Configure(new Vector2(68, 68), 15);
            Rounded(Rect(card, "Grade", -77, 108, 92, 34), new Color(1f, .88f, .75f), 17);
            Text(card, font, i == 0 ? "저학년" : "고학년", -77, 108, 92, 34, 20, accent);
            var level = Text(card, font, "", 149, 108, 142, 34, 21, accent);
            var name = Label(card, "", 50, 68, 342, 43, 28);
            var description = Label(card, "", 50, 19, 342, 59, 21);
            name.alignment = description.alignment = TextAlignmentOptions.Left;
            description.textWrappingMode = TextWrappingModes.Normal;
            description.enableAutoSizing = true;
            description.fontSizeMin = 17;
            description.fontSizeMax = 21;
            var stats = Text(card, font, "", 0, -29, 454, 34, 19, new Color(.58f, .38f, .33f));
            stats.enableAutoSizing = true;
            stats.fontSizeMin = 16;
            stats.fontSizeMax = 19;
            Fill(Rect(card, "Rule", 0, -53, 426, 2), border);
            Text(card, font, i == 0 ? "한 발당 피해" : "범위 피해", -104, -76, 228, 28, 19, accent);
            var effect = Text(card, font, "", -104, -110, 228, 41, 27, new Color(.26f, .51f, .22f));
            var button = Action(card, "강화  1 P", 122, -97, 187, 60, true);
            return (card, name, description, stats, level, effect, button);
        }

        private TMP_Text Label(Transform parent, string value, float x, float y, float w, float h, float size)
            => Text(parent, font, value, x, y, w, h, size, Ink);

        private Button Action(Transform parent, string title, float x, float y, float w, float h, bool primary = false)
        {
            var rect = Rect(parent, title, x, y, w, h);
            var button = Clickable(Fill(rect, Color.white, primary ? view.ConfirmButton.image.sprite : secondary));
            Label(rect, title, 0, 0, w - 12, h, primary ? 21 : 29);
            return button;
        }
    }
}
