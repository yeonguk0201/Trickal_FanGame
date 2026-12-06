namespace TrickalFanGame.Enemy
{
    public interface IBossPatternRuntime
    {
        void BeginCombat(UnityEngine.Transform target, int seed, float now);
        bool CanSelect(BossPatternExecution execution);
        void OnPatternStateChanged(BossActionState state, BossPatternExecution execution, float stateEndsAt);
        bool TryExecute(BossPatternExecution execution);
        void TickPattern(BossActionState state, BossPatternExecution execution, float now);
    }

    public interface IBossPatternSelectionPolicy
    {
        int GetSelectionWeight(BossPatternExecution execution);
    }

    // BossController normally never picks the same pattern twice in a row. A runtime can exempt patterns from that rule.
    public interface IBossPatternRepeatPolicy
    {
        bool AllowsConsecutive(BossPatternExecution execution);
    }
}
