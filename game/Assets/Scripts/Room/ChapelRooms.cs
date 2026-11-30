namespace TrickalFanGame.Room
{
    public enum ChapelRoomStatus
    {
        // An ordinary secret room (or any other room).
        None,
        // The 교단 with its keeper.
        Open,
        // The 교단 the player was thrown out of: its hidden passages stay sealed for the rest of the Run.
        Closed,
    }

    // Chapel-1: how a generated secret room that rolled the 교단 is shown in this Run. After an expulsion the
    // expelled chapel closes and every other chapel of the Run is a plain secret room (2026-11-30 사용자 결정).
    public static class ChapelRooms
    {
        public static ChapelRoomStatus Status(GeneratedRoomNode node, RunProgress progress)
        {
            if (node == null || !node.IsChapel) return ChapelRoomStatus.None;
            if (progress == null || !progress.IsExpelledFromChapel) return ChapelRoomStatus.Open;
            return progress.ChapelExpulsionRoomId == node.RoomId ? ChapelRoomStatus.Closed : ChapelRoomStatus.None;
        }

        public static bool IsOpen(GeneratedRoomNode node, RunProgress progress) =>
            Status(node, progress) == ChapelRoomStatus.Open;
    }
}
