using System;
using TMPro;
using TrickalFanGame.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrickalFanGame.Room
{
    [DisallowMultipleComponent]
    public sealed class SecretReturnLadder : MonoBehaviour
    {
        public const string EnterPrompt = "[E] 돌아가기";
        private const float InteractionRadius = 0.95f;
        private static readonly Vector2 InteractionOffset = new(0f, -0.25f);

        private RoomGraphController graph;
        private RoomNode room;
        private RoomNode returnRoom;
        private Vector2 returnArrival;
        private Func<bool> modalIsOpen;
        private SpriteRenderer artwork;
        private SpriteRenderer shadow;
        private TextMeshPro prompt;

        public bool HasReturnRoute => returnRoom != null;
        // Only a pit arrival needs a way back, so the ladder stays out of sight on any other visit.
        public bool IsShown => artwork != null && artwork.enabled;

        public void Configure(RoomGraphController configuredGraph, RoomNode configuredRoom, Func<bool> isModalOpen)
        {
            graph = configuredGraph;
            room = configuredRoom;
            modalIsOpen = isModalOpen;
            if (artwork != null) return;

            shadow = Draw("Shadow", "secret-return-ladder-shadow", new Vector2(0.81f, 0.35f), 1.86f, 0);
            artwork = Draw("Ladder", "secret-return-ladder", new Vector2(0.26f, 0.98f), 2.22f, 1);
            RefreshVisibility();

            GameObject label = new("Interaction Prompt", typeof(RectTransform), typeof(TextMeshPro));
            label.transform.SetParent(transform, false);
            prompt = label.GetComponent<TextMeshPro>();
            prompt.text = EnterPrompt;
            prompt.fontSize = 3.5f;
            prompt.alignment = TextAlignmentOptions.Center;
            prompt.sortingOrder = PlayerMovement.AboveBodySortingOrder + PlayerFlight.FlyingSortingOrderBoost + 1;
            RectTransform rect = (RectTransform)label.transform;
            rect.localPosition = new Vector3(0.35f, 2.28f, 0f);
            rect.sizeDelta = new Vector2(5f, 1f);
            label.SetActive(false);
        }

        private SpriteRenderer Draw(string name, string resource, Vector2 offset, float height, int sortingOrder)
        {
            GameObject visual = new(name, typeof(SpriteRenderer));
            visual.transform.SetParent(transform, false);
            visual.transform.localPosition = offset;
            SpriteRenderer renderer = visual.GetComponent<SpriteRenderer>();
            renderer.sprite = Resources.Load<Sprite>("FairyKingdomArtwork/" + resource);
            renderer.sortingOrder = sortingOrder;
            if (renderer.sprite == null)
                Debug.LogError($"Missing secret return ladder sprite: {resource}.", this);
            else
                visual.transform.localScale = Vector3.one * (height / renderer.sprite.bounds.size.y);
            return renderer;
        }

        public void SetReturnRoute(RoomNode source, Vector2 arrival)
        {
            returnRoom = source;
            returnArrival = arrival;
            RefreshVisibility();
        }

        private void RefreshVisibility()
        {
            bool shown = HasReturnRoute;
            if (artwork != null) artwork.enabled = shown;
            if (shadow != null) shadow.enabled = shown;
        }

        private void OnDisable()
        {
            returnRoom = null;
            RefreshVisibility();
            if (prompt != null) prompt.gameObject.SetActive(false);
        }

        public bool TryReturn(PlayerMovement player)
        {
            if (!CanInteract(player) || !graph.TryTeleport(room, returnRoom, returnArrival, player)) return false;
            returnRoom = null;
            RefreshVisibility();
            return true;
        }

        private bool CanInteract(PlayerMovement player) =>
            isActiveAndEnabled && player != null && HasReturnRoute &&
            !RoomTransitionWipe.IsBusy && modalIsOpen?.Invoke() != true &&
            (player.StandingPosition - ((Vector2)transform.position + InteractionOffset)).sqrMagnitude <=
            InteractionRadius * InteractionRadius &&
            graph != null && graph.CanTeleport(room, returnRoom, player);

        private void Update()
        {
            PlayerMovement player = graph != null ? graph.Player : null;
            bool canInteract = Time.timeScale > 0f && CanInteract(player);
            if (prompt != null) prompt.gameObject.SetActive(canInteract);
            if (canInteract && Keyboard.current?.eKey.wasPressedThisFrame == true) TryReturn(player);
            if (artwork == null || player == null) return;

            bool behind = player.FeetPosition.y > transform.position.y;
            bool flying = player.GetComponent<PlayerFlight>()?.IsFlying == true;
            artwork.sortingOrder = FloorAdvancePortal.SortingOrderFor(behind, flying);
        }
    }
}
