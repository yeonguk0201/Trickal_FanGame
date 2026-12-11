using System;
using TMPro;
using TrickalFanGame.Character;
using TrickalFanGame.Meta;
using TrickalFanGame.Network;
using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    // Menu-3: the character shown in the middle of the character select screen and its info panel.
    // Display only; selection and confirmation stay in FrontendCharacterSelectionView.
    public sealed class FrontendCharacterDetailsView : MonoBehaviour
    {
        public static readonly Color FilledSegment = new(0.56f, 0.36f, 0.67f, 1f);
        public static readonly Color EmptySegment = new(1f, 1f, 1f, 1f);

        [SerializeField] private Image previewImage;
        [SerializeField] private Image faceImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text epithetText;
        [SerializeField] private TMP_Text introductionText;
        [SerializeField] private Image[] healthSegments;
        [SerializeField] private Image[] skillPointSegments;
        [SerializeField] private Image[] attackSegments;
        [SerializeField] private Image basicSkillIcon;
        [SerializeField] private TMP_Text basicSkillDescriptionText;

        // Skill row: basic, low-grade and high-grade tiles. Hovering a tile shows its description (and the name and
        // numbers of the low- and high-grade skills).
        [SerializeField] private Image lowGradeSkillIcon;
        [SerializeField] private Image highGradeSkillIcon;
        [SerializeField] private ShopHoverTarget[] skillTiles = Array.Empty<ShopHoverTarget>();
        [SerializeField] private GameObject skillTip;
        [SerializeField] private TMP_Text skillTipNameText;
        [SerializeField] private TMP_Text skillTipDescriptionText;

        public CharacterDefinition Character { get; private set; }
        public TMP_Text NameText => nameText;
        public Image PreviewImage => previewImage;
        public GameObject SkillTip => skillTip;
        public TMP_Text SkillTipNameText => skillTipNameText;
        public TMP_Text SkillTipDescriptionText => skillTipDescriptionText;
        public int SkillTileCount => skillTiles?.Length ?? 0;

        public void Configure(Image preview, Image face, TMP_Text characterName, TMP_Text epithet, TMP_Text introduction,
            Image[] health, Image[] skillPoints, Image[] attack, Image skillIcon, TMP_Text skillDescription)
        {
            previewImage = preview;
            faceImage = face;
            nameText = characterName;
            epithetText = epithet;
            introductionText = introduction;
            healthSegments = health;
            skillPointSegments = skillPoints;
            attackSegments = attack;
            basicSkillIcon = skillIcon;
            basicSkillDescriptionText = skillDescription;
        }

        // Tiles in order: basic, low-grade, high-grade.
        public void ConfigureSkillTips(Image lowGradeIcon, Image highGradeIcon, ShopHoverTarget[] tiles, GameObject tip,
            TMP_Text tipName, TMP_Text tipDescription)
        {
            lowGradeSkillIcon = lowGradeIcon;
            highGradeSkillIcon = highGradeIcon;
            skillTiles = tiles ?? Array.Empty<ShopHoverTarget>();
            skillTip = tip;
            skillTipNameText = tipName;
            skillTipDescriptionText = tipDescription;
        }

        private void OnEnable()
        {
            foreach (ShopHoverTarget tile in skillTiles)
            {
                if (tile == null) continue;
                tile.Entered += ShowTipFor;
                tile.Exited += HideTipFor;
            }
            HideSkillTip();
        }

        private void OnDisable()
        {
            foreach (ShopHoverTarget tile in skillTiles)
            {
                if (tile == null) continue;
                tile.Entered -= ShowTipFor;
                tile.Exited -= HideTipFor;
            }
            HideSkillTip();
        }

        private void ShowTipFor(ShopHoverTarget tile) => ShowSkillTip(Array.IndexOf(skillTiles, tile));

        private void HideTipFor(ShopHoverTarget tile) => HideSkillTip();

        public const string TipNumberColor = "#FFD98A";
        private const float TipPadding = 16f;
        private const float TipNameGap = 6f;

        // 0 basic, 1 low-grade, 2 high-grade. The basic skill shows its description alone, centred; the others add
        // their name above and their numbers at this PC's current skill level below.
        public void ShowSkillTip(int index)
        {
            if (skillTip == null || Character == null || index < 0 || index > 2) return;
            CharacterProgressDto progress = index == 0 ? null : LocalProgression.Current(Character.CharacterId);
            string skillName = index switch
            {
                0 => string.Empty,
                1 => Character.LowGradeSkillName,
                _ => Character.HighGradeSkillName,
            };
            string description = index switch
            {
                0 => Character.BasicSkillDescription,
                1 => $"{Character.LowGradeSkillDescription}\n<color={TipNumberColor}>" +
                     $"{SkillDetailText.LowGradeSummary(progress?.lowGradeSkillLevel ?? 1)}</color>",
                _ => $"{Character.HighGradeSkillDescription}\n<color={TipNumberColor}>" +
                     $"{SkillDetailText.HighGradeSummary(progress?.highGradeSkillLevel ?? 1)}</color>",
            };
            SetText(skillTipNameText, skillName);
            SetText(skillTipDescriptionText, description);
            skillTip.SetActive(true);
            LayoutTip(!string.IsNullOrEmpty(skillName));
        }

        // The tip grows to its text and keeps its bottom edge just above the skill tiles.
        private void LayoutTip(bool hasName)
        {
            if (skillTipDescriptionText == null) return;
            var tip = (RectTransform)skillTip.transform;
            if (skillTipNameText != null) skillTipNameText.gameObject.SetActive(hasName);
            RectTransform body = skillTipDescriptionText.rectTransform;
            float bodyHeight = skillTipDescriptionText.GetPreferredValues(skillTipDescriptionText.text, body.sizeDelta.x, 0f).y;
            float nameHeight = hasName && skillTipNameText != null ? skillTipNameText.rectTransform.sizeDelta.y : 0f;
            float gap = hasName ? TipNameGap : 0f;
            float height = TipPadding * 2f + nameHeight + gap + bodyHeight;
            tip.sizeDelta = new Vector2(tip.sizeDelta.x, height);
            if (hasName && skillTipNameText != null)
                skillTipNameText.rectTransform.anchoredPosition = new Vector2(0f, height / 2f - TipPadding - nameHeight / 2f);
            body.sizeDelta = new Vector2(body.sizeDelta.x, bodyHeight);
            body.anchoredPosition = new Vector2(0f, -height / 2f + TipPadding + bodyHeight / 2f);
        }

        public void HideSkillTip()
        {
            if (skillTip != null) skillTip.SetActive(false);
        }

        public void Bind(CharacterDefinition character)
        {
            Character = character;
            if (character == null) return;
            SetSprite(previewImage, character.Portrait);
            StandingPortraitView.Apply(previewImage, character);
            SetSprite(faceImage, character.SlotPortrait);
            SetText(nameText, character.DisplayName);
            SetText(epithetText, character.Epithet);
            SetText(introductionText, character.Introduction);
            SetRating(healthSegments, character.HealthRating);
            SetRating(skillPointSegments, character.SkillPointRating);
            SetRating(attackSegments, character.AttackRating);
            SetSprite(basicSkillIcon, character.BasicSkillIcon);
            SetText(basicSkillDescriptionText, character.BasicSkillDescription);
            SetSprite(lowGradeSkillIcon, character.LowGradeSkillIcon);
            SetSprite(highGradeSkillIcon, character.HighGradeSkillIcon);
            HideSkillTip();
        }

        private static void SetSprite(Image image, Sprite sprite)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        private static void SetText(TMP_Text text, string value)
        {
            if (text != null) text.text = value ?? string.Empty;
        }

        private static void SetRating(Image[] segments, int rating)
        {
            if (segments == null) return;
            for (int i = 0; i < segments.Length; i++)
                if (segments[i] != null) segments[i].color = i < rating ? FilledSegment : EmptySegment;
        }
    }
}
