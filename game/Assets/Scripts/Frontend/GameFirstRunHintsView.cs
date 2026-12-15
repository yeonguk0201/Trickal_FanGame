using System.Linq;
using TMPro;
using TrickalFanGame.Data;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // Help-0 (docs/42): two one-shot hints for new players.
    // - The first Run's first room shows a short control guide (이동·공격) until the player leaves the room. It shows
    //   once; the settings toggle (LocalSettings.ControlGuidePending) turns it on again for the next Run.
    // - The first bomb pickup shows "F로 폭탄 놓기" for a few seconds (LocalSettings.BombNoticePending).
    // Neither blocks input or game time.
    [DisallowMultipleComponent]
    public sealed class GameFirstRunHintsView : MonoBehaviour
    {
        public const float DefaultBombNoticeSeconds = 3f;
        // Keys in light gold on the dark hint panels, like the 조작 help list.
        public const string KeyColor = "#FFE9A8";

        [SerializeField] private RunProgress runProgress;
        [SerializeField] private CanvasGroup guideGroup;
        [SerializeField] private TMP_Text guideText;
        [SerializeField] private CanvasGroup bombNoticeGroup;
        [SerializeField] private TMP_Text bombNoticeText;
        [SerializeField, Min(0.1f)] private float bombNoticeSeconds = DefaultBombNoticeSeconds;

        private bool guideHandled;
        private int guideFloor;
        private int guideRoom;
        private int lastBombCount;
        private float bombNoticeRemaining;
        private bool subscribed;

        public RunProgress Progress => runProgress;
        public CanvasGroup GuideGroup => guideGroup;
        public TMP_Text GuideText => guideText;
        public CanvasGroup BombNoticeGroup => bombNoticeGroup;
        public TMP_Text BombNoticeText => bombNoticeText;
        public float BombNoticeSeconds => bombNoticeSeconds;
        public bool IsGuideShown { get; private set; }
        public bool IsBombNoticeShown => bombNoticeRemaining > 0f;

        public static string KeyOf(string action) =>
            GameControls.Bindings.First(binding => binding.Action == action).Key;

        // Two lines from the shared key list, so a changed key changes the guide too.
        public static string GuideMessage =>
            $"<b><color={KeyColor}>{KeyOf("이동")}</color></b>  이동\n" +
            $"<b><color={KeyColor}>{KeyOf("기본 공격")}</color></b>  공격";

        public static string BombNoticeMessage =>
            $"<b><color={KeyColor}>{KeyOf("폭탄")}</color></b>로 폭탄 놓기";

        public static string PlainGuideText => $"{KeyOf("이동")} 이동 {KeyOf("기본 공격")} 공격";
        public static string PlainBombNoticeText => $"{KeyOf("폭탄")}로 폭탄 놓기";

        public void Configure(RunProgress progress, CanvasGroup configuredGuideGroup, TMP_Text configuredGuideText,
            CanvasGroup configuredBombGroup, TMP_Text configuredBombText,
            float configuredBombSeconds = DefaultBombNoticeSeconds)
        {
            Unsubscribe();
            runProgress = progress;
            guideGroup = configuredGuideGroup;
            guideText = configuredGuideText;
            bombNoticeGroup = configuredBombGroup;
            bombNoticeText = configuredBombText;
            bombNoticeSeconds = Mathf.Max(0.1f, configuredBombSeconds);
            if (guideText != null) guideText.text = GuideMessage;
            if (bombNoticeText != null) bombNoticeText.text = BombNoticeMessage;
            if (isActiveAndEnabled) Subscribe();
        }

        private void OnEnable()
        {
            guideHandled = false;
            SetGuide(false);
            HideBombNotice();
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
            SetGuide(false);
            HideBombNotice();
        }

        private void Update() => Tick(Time.unscaledDeltaTime);

        // Called every frame; public so the verifier can drive it without Play Mode.
        public void Tick(float unscaledDeltaTime)
        {
            if (runProgress == null) return;
            // A Run reset in place (floor 0) arms the guide for the next first room.
            if (runProgress.CurrentFloor < 1) guideHandled = false;
            // The Run has entered its first room once the progress knows a floor.
            if (!guideHandled && runProgress.CurrentFloor >= 1 && !runProgress.IsProgressionStopped)
            {
                guideHandled = true;
                if (LocalSettings.ControlGuidePending)
                {
                    guideFloor = runProgress.CurrentFloor;
                    guideRoom = runProgress.CurrentRoom;
                    SetGuide(true);
                    LocalSettings.ControlGuidePending = false;
                }
            }

            if (IsGuideShown && (runProgress.IsProgressionStopped || runProgress.CurrentFloor != guideFloor ||
                                 runProgress.CurrentRoom != guideRoom))
                SetGuide(false);

            if (bombNoticeRemaining > 0f)
            {
                bombNoticeRemaining -= Mathf.Max(0f, unscaledDeltaTime);
                if (bombNoticeRemaining <= 0f) HideBombNotice();
            }
        }

        private void HandleResourceChanged(RunResourceType type, int count)
        {
            if (type != RunResourceType.Bomb) return;
            bool gained = count > lastBombCount;
            lastBombCount = count;
            if (!gained || !LocalSettings.BombNoticePending) return;
            LocalSettings.BombNoticePending = false;
            bombNoticeRemaining = bombNoticeSeconds;
            if (bombNoticeText != null) bombNoticeText.text = BombNoticeMessage;
            if (bombNoticeGroup != null) bombNoticeGroup.alpha = 1f;
        }

        private void SetGuide(bool shown)
        {
            IsGuideShown = shown;
            if (shown && guideText != null) guideText.text = GuideMessage;
            if (guideGroup == null) return;
            guideGroup.alpha = shown ? 1f : 0f;
            guideGroup.interactable = false;
            guideGroup.blocksRaycasts = false;
        }

        private void HideBombNotice()
        {
            bombNoticeRemaining = 0f;
            if (bombNoticeGroup == null) return;
            bombNoticeGroup.alpha = 0f;
            bombNoticeGroup.interactable = false;
            bombNoticeGroup.blocksRaycasts = false;
        }

        private void Subscribe()
        {
            if (subscribed || runProgress == null) return;
            lastBombCount = runProgress.GetResourceCount(RunResourceType.Bomb);
            runProgress.ResourceChanged += HandleResourceChanged;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            if (runProgress != null) runProgress.ResourceChanged -= HandleResourceChanged;
            subscribed = false;
        }
    }
}
