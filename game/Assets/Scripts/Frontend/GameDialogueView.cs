using System;
using System.Collections.Generic;
using TMPro;
using TrickalFanGame.Audio;
using TrickalFanGame.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    public readonly struct DialogueLine
    {
        public DialogueLine(string speaker, Sprite portrait, string text)
        {
            Speaker = speaker;
            Portrait = portrait;
            Text = text;
        }

        public string Speaker { get; }
        public Sprite Portrait { get; }
        public string Text { get; }
    }

    // Chapel-1: the conversation box (2026-11-30 사용자 시안): a slightly see-through white box at the bottom of the
    // screen, the speaker's round portrait on its left, the name on a black tag at its top left and the line in dark
    // text. Lines appear letter by letter; E, Space, Enter or a click shows the whole line, then the next one. The
    // player stands still while it is open, and the pause menu stays closed.
    [DisallowMultipleComponent]
    public sealed class GameDialogueView : MonoBehaviour
    {
        public const float DefaultCharactersPerSecond = 40f;
        // 2026-12-07: each blip's pitch varies a little so one recording types out as "뚜뚜두두".
        public const float BlipPitchMin = 0.92f;
        public const float BlipPitchMax = 1.1f;

        private static readonly List<GameDialogueView> openViews = new();

        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image portrait;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text lineText;
        [SerializeField] private GameObject nextIndicator;
        [SerializeField] private PlayerActionState playerActionState;
        [SerializeField, Min(1f)] private float charactersPerSecond = DefaultCharactersPerSecond;

        private readonly List<DialogueLine> lines = new();
        private Action finished;
        private float revealed;
        private int openedFrame = -1;
        private int closedFrame = -1;

        public CanvasGroup CanvasGroup => canvasGroup;
        public Image Portrait => portrait;
        public TMP_Text NameText => nameText;
        public TMP_Text LineText => lineText;
        public GameObject NextIndicator => nextIndicator;
        public PlayerActionState PlayerActionState => playerActionState;
        public bool IsOpen { get; private set; }
        public int LineIndex { get; private set; }
        public int LineCount => lines.Count;
        public int ClosedFrame => closedFrame;
        public string CurrentSpeaker => IsOpen ? lines[LineIndex].Speaker : string.Empty;
        public string CurrentText => IsOpen ? lines[LineIndex].Text : string.Empty;
        public bool IsLineFullyShown => !IsOpen || revealed >= CurrentText.Length;
        // The key that closed the box must not open the pause menu in the same frame.
        public bool BlocksPause => IsOpen || closedFrame == Time.frameCount;
        // The key that closed the box must not start a new conversation in the same frame.
        public bool WasClosedThisFrame => closedFrame == Time.frameCount;

        public static bool AnyBlocksPause
        {
            get
            {
                foreach (GameDialogueView view in openViews)
                    if (view != null && view.BlocksPause) return true;
                return false;
            }
        }

        public void Configure(CanvasGroup configuredGroup, Image configuredPortrait, TMP_Text configuredName,
            TMP_Text configuredLine, GameObject configuredNextIndicator, PlayerActionState configuredActionState)
        {
            canvasGroup = configuredGroup;
            portrait = configuredPortrait;
            nameText = configuredName;
            lineText = configuredLine;
            nextIndicator = configuredNextIndicator;
            playerActionState = configuredActionState;
            Hide();
        }

        public void ConfigurePlayer(PlayerActionState configuredActionState)
        {
            if (IsOpen && playerActionState != null) playerActionState.SetDialogueBlocked(false);
            playerActionState = configuredActionState;
            if (IsOpen && playerActionState != null) playerActionState.SetDialogueBlocked(true);
        }

        private void OnEnable()
        {
            if (!openViews.Contains(this)) openViews.Add(this);
            if (!IsOpen) Hide();
        }

        private void OnDisable()
        {
            Close(false);
            openViews.Remove(this);
        }

        // Replaces nothing: a box that is already open refuses a new conversation.
        public bool TryShow(IReadOnlyList<DialogueLine> conversation, Action onFinished)
        {
            if (IsOpen || conversation == null || conversation.Count == 0) return false;
            lines.Clear();
            foreach (DialogueLine line in conversation) lines.Add(line);
            finished = onFinished;
            IsOpen = true;
            openedFrame = Time.frameCount;
            if (playerActionState != null) playerActionState.SetDialogueBlocked(true);
            CombatSfx.Play(CombatSfxCue.DialogueOpen);
            ShowLine(0);
            return true;
        }

        // Shows the whole line if it is still appearing, otherwise moves on; after the last line the box closes and
        // the conversation's callback runs.
        public bool Advance()
        {
            if (!IsOpen) return false;
            if (!IsLineFullyShown)
            {
                revealed = CurrentText.Length;
                ApplyReveal();
                return true;
            }

            CombatSfx.Play(CombatSfxCue.DialogueAdvance);
            if (LineIndex + 1 < lines.Count)
            {
                ShowLine(LineIndex + 1);
                return true;
            }

            Close(true);
            return true;
        }

        // Closing early (death, floor change) skips the callback.
        public void Close(bool invokeFinished)
        {
            if (!IsOpen) return;
            IsOpen = false;
            closedFrame = Time.frameCount;
            Action callback = finished;
            finished = null;
            lines.Clear();
            Hide();
            if (playerActionState != null) playerActionState.SetDialogueBlocked(false);
            if (invokeFinished) callback?.Invoke();
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (!IsLineFullyShown)
            {
                int before = Mathf.FloorToInt(revealed);
                revealed = Mathf.Min(CurrentText.Length, revealed + Time.unscaledDeltaTime * charactersPerSecond);
                if (RevealsSpokenLetter(CurrentText, before, Mathf.FloorToInt(revealed))) PlayBlip();
                ApplyReveal();
            }

            // The key that opened the box must not skip its first line.
            if (Time.frameCount != openedFrame && WasAdvancePressed()) Advance();
        }

        // A letter or digit came into view between `from` and `to`; spaces and punctuation stay silent.
        public static bool RevealsSpokenLetter(string text, int from, int to)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int index = Mathf.Max(0, from); index < Mathf.Min(to, text.Length); index++)
                if (char.IsLetterOrDigit(text[index])) return true;
            return false;
        }

        // The cue's minimum interval drops blips that come too close, so a fast line does not buzz.
        private static void PlayBlip()
        {
            CombatSfx.CountRequest(CombatSfxCue.DialogueBlip);
            GameAudioController.Instance?.PlayCombatVoice(CombatSfxCue.DialogueBlip, false,
                UnityEngine.Random.Range(BlipPitchMin, BlipPitchMax));
        }

        private static bool WasAdvancePressed()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame ||
                                     keyboard.enterKey.wasPressedThisFrame ||
                                     keyboard.numpadEnterKey.wasPressedThisFrame)) return true;
            return Mouse.current?.leftButton.wasPressedThisFrame == true;
        }

        private void ShowLine(int index)
        {
            LineIndex = index;
            DialogueLine line = lines[index];
            revealed = 0f;
            if (nameText != null) nameText.text = line.Speaker;
            if (portrait != null)
            {
                portrait.sprite = line.Portrait;
                portrait.enabled = line.Portrait != null;
                portrait.preserveAspect = true;
            }
            if (lineText != null) lineText.text = line.Text;
            if (canvasGroup != null) canvasGroup.alpha = 1f;
            ApplyReveal();
        }

        private void ApplyReveal()
        {
            if (lineText != null) lineText.maxVisibleCharacters = Mathf.FloorToInt(revealed);
            if (nextIndicator != null) nextIndicator.SetActive(IsLineFullyShown);
        }

        private void Hide()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            if (nextIndicator != null) nextIndicator.SetActive(false);
        }
    }
}
