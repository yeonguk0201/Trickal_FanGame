using System;
using UnityEngine;

namespace TrickalFanGame.Player
{
    public enum PlayerActionPhase
    {
        Normal,
        UltimateDashing,
        UltimateImpactRecovery,
        UltimateCoastRecovery,
    }

    [DisallowMultipleComponent]
    public sealed class PlayerActionState : MonoBehaviour
    {
        public PlayerActionPhase Phase { get; private set; } = PlayerActionPhase.Normal;
        public Vector2 DashDirection { get; private set; } = Vector2.down;
        public float DashSpeedMultiplier { get; private set; } = 1f;
        public bool IsRewardSelectionBlocked { get; private set; }
        // Shop-0: the shop UI is open. Blocks the same actions as a pending reward selection.
        public bool IsShopBlocked { get; private set; }
        // The last boss is down and the VICTORY sequence runs: 에르핀 stands still for her jump for joy.
        public bool IsVictoryBlocked { get; private set; }
        // Chapel-1: a dialogue box is open; the player stands still until it closes.
        public bool IsDialogueBlocked { get; private set; }
        // Magic-1: the wings vanished over a pit and the player is falling in (PlayerPitFall).
        public bool IsFallBlocked { get; private set; }
        public bool IsInputBlocked => IsRewardSelectionBlocked || IsShopBlocked || IsVictoryBlocked ||
                                      IsDialogueBlocked || IsFallBlocked;

        public bool IsDashing => Phase == PlayerActionPhase.UltimateDashing;
        public bool IsImpactRecovering => Phase == PlayerActionPhase.UltimateImpactRecovery;
        public bool IsCoastRecovering => Phase == PlayerActionPhase.UltimateCoastRecovery;
        public bool IsRecovering => IsImpactRecovering || IsCoastRecovering;
        public bool CanMove => !IsInputBlocked &&
                               (Phase == PlayerActionPhase.Normal || IsDashing || IsCoastRecovering);
        public bool CanBasicAttack => !IsInputBlocked && Phase == PlayerActionPhase.Normal;
        public bool CanUseLowerGradeSkill => !IsInputBlocked && Phase == PlayerActionPhase.Normal;
        public bool CanStartUltimate => !IsInputBlocked && Phase == PlayerActionPhase.Normal;
        public bool CanTransition => !IsInputBlocked && Phase == PlayerActionPhase.Normal;

        public event Action<PlayerActionPhase> Changed;

        public void SetRewardSelectionBlocked(bool blocked)
        {
            if (blocked && !IsRewardSelectionBlocked && Phase != PlayerActionPhase.Normal)
            {
                ForceNormal();
            }

            IsRewardSelectionBlocked = blocked;
        }

        public void SetShopBlocked(bool blocked)
        {
            IsShopBlocked = blocked;
        }

        public void SetDialogueBlocked(bool blocked)
        {
            if (blocked && !IsDialogueBlocked && Phase != PlayerActionPhase.Normal) ForceNormal();
            IsDialogueBlocked = blocked;
        }

        public void SetFallBlocked(bool blocked)
        {
            if (blocked && !IsFallBlocked && Phase != PlayerActionPhase.Normal) ForceNormal();
            IsFallBlocked = blocked;
        }

        public void SetVictoryBlocked(bool blocked)
        {
            if (blocked && !IsVictoryBlocked && Phase != PlayerActionPhase.Normal) ForceNormal();
            IsVictoryBlocked = blocked;
        }

        public bool TryBeginUltimate(Vector2 initialDirection, float speedMultiplier)
        {
            if (!CanStartUltimate)
            {
                return false;
            }

            DashDirection = initialDirection.sqrMagnitude > 0.001f
                ? initialDirection.normalized
                : Vector2.down;
            DashSpeedMultiplier = Mathf.Max(1f, speedMultiplier);
            SetPhase(PlayerActionPhase.UltimateDashing);
            return true;
        }

        public bool TryUpdateDashDirection(Vector2 direction)
        {
            if (!IsDashing || direction.sqrMagnitude <= 0.001f)
            {
                return false;
            }

            DashDirection = direction.normalized;
            return true;
        }

        public bool TryBeginImpactRecovery()
        {
            if (!IsDashing)
            {
                return false;
            }

            DashSpeedMultiplier = 0f;
            SetPhase(PlayerActionPhase.UltimateImpactRecovery);
            return true;
        }

        public bool TryBeginCoastRecovery()
        {
            if (!IsDashing)
            {
                return false;
            }

            SetPhase(PlayerActionPhase.UltimateCoastRecovery);
            return true;
        }

        public bool TryUpdateCoastSpeed(float speedMultiplier)
        {
            if (!IsCoastRecovering)
            {
                return false;
            }

            DashSpeedMultiplier = Mathf.Max(0f, speedMultiplier);
            return true;
        }

        public bool TryCompleteRecovery()
        {
            if (!IsRecovering)
            {
                return false;
            }

            DashSpeedMultiplier = 1f;
            SetPhase(PlayerActionPhase.Normal);
            return true;
        }

        public void ForceNormal()
        {
            DashSpeedMultiplier = 1f;
            SetPhase(PlayerActionPhase.Normal);
        }

        private void SetPhase(PlayerActionPhase nextPhase)
        {
            if (Phase == nextPhase)
            {
                return;
            }

            Phase = nextPhase;
            Changed?.Invoke(Phase);
        }
    }
}
