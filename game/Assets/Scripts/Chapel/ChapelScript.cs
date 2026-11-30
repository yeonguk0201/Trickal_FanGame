using TrickalFanGame.Room;

namespace TrickalFanGame.Chapel
{
    // Chapel-1: every name and line the 교단 shows, in one place so the script can be edited without touching rules.
    public static class ChapelScript
    {
        public const string NereName = "네르";
        public const string SpeakyName = "스피키";
        public const string NereArtworkKey = "nere";
        public const string SpeakyArtworkKey = "speaky-as-nere";
        // Round portraits for the dialogue box, cut from the same artwork.
        public const string NereDialogueArtworkKey = "nere-dialogue";
        public const string SpeakyDialogueArtworkKey = "speaky-as-nere-dialogue";
        // 네르's faces once she is hit (2026-12-01 사용자 원화): uneasy for the first lines, axe in hand for the last one.
        public const string NereHurtDialogueArtworkKey = "nere-dialogue-hurt";
        public const string NereAngryDialogueArtworkKey = "nere-dialogue-angry";
        public const string TalkPrompt = "[E]대화하기";

        // Lines for 네르 (2026-12-01 사용자 대사).
        public const string NereGreeting = "세계수 교단에 오신걸 환영합니다.";
        // 스피키 imitates 네르, so she introduces herself as 네르.
        public const string SpeakyGreeting = "어, 어서 오세요! 에헴.";

        public static readonly string[] NereIntro =
        {
            "안녕하세요, 세계수 교단의 사제장 네르입니다.",
            "교단에 찾아와주셔서 감사해요.",
            "자 여기 교주님께서 남기신 선물이 있어요. 하나 골라보세요.",
        };

        // Talking again before the 3택1 is taken.
        public const string NereChooseAgain = "아직 고르지 않으셨군요. 천천히 고르세요.";
        public const string NereAfterGift = "그럼 세계수님의 축복이 있길.";

        public static readonly string[] NereExpulsion =
        {
            "이게... 뭐하는 짓이죠?",
            "감히 교단의 사제장에게 손을 대다니...",
            "도끼로 머리를 찍어드리겠습니다!!!",
        };

        // The portrait for each NereExpulsion line: only the last one, her threat before the expulsion, is angry.
        public static string NereExpulsionArtworkKey(int lineIndex) =>
            lineIndex >= NereExpulsion.Length - 1 ? NereAngryDialogueArtworkKey : NereHurtDialogueArtworkKey;

        public static readonly string[] SpeakyIntro =
        {
            "히히 세계수 교단의 사제장 네르랍니다!",
            "오늘은 특별히 사제장이 선물을 드릴게요! 진짜 사제장이요!",
        };

        public const string SpeakyAfterGift = "네? 스피키요? 그게 누구죠?";
        // Chapel-2 turns this into the 스피키 fight; until then she only complains.
        public const string SpeakyHurt = "흐에엥 스피키 때리지 마세요!";

        public static string KeeperName(ChapelKeeperKind keeper) =>
            keeper == ChapelKeeperKind.Speaky ? SpeakyName : NereName;

        public static string ArtworkKey(ChapelKeeperKind keeper) =>
            keeper == ChapelKeeperKind.Speaky ? SpeakyArtworkKey : NereArtworkKey;

        public static string DialogueArtworkKey(ChapelKeeperKind keeper) =>
            keeper == ChapelKeeperKind.Speaky ? SpeakyDialogueArtworkKey : NereDialogueArtworkKey;

        public static string Greeting(ChapelKeeperKind keeper) =>
            keeper == ChapelKeeperKind.Speaky ? SpeakyGreeting : NereGreeting;

        public static string GiftLine(SpeakyGiftResult result) => result.Kind switch
        {
            SpeakyGiftKind.Gold => $"세계수님의 축복이에요! 골드 {result.Amount}개!",
            SpeakyGiftKind.Bomb => "축복받은 폭탄이에요! …아마도요.",
            SpeakyGiftKind.Key => "교단 창고 열쇠예요! 교주님한테는 비밀이에요?",
            SpeakyGiftKind.LoseHeart => "축복의 꿀밤! …앗, 너무 셌나?",
            SpeakyGiftKind.LoseSP => "기도는 따분하니까 기운만 살짝 가져갈게요오~",
            SpeakyGiftKind.LoseGold => "헌금 감사합니다~! 여왕님 식비가 참 많이 들거든요오.",
            _ => "어라? 줄 게 없네요. 헤헤.",
        };

        // Every character the 교단 can show, for the TMP font check.
        public static string AllText()
        {
            string text = NereName + SpeakyName + TalkPrompt + NereGreeting + SpeakyGreeting + NereChooseAgain +
                          NereAfterGift + SpeakyAfterGift + SpeakyHurt + string.Concat(NereIntro) +
                          string.Concat(NereExpulsion) + string.Concat(SpeakyIntro) + "0123456789";
            foreach (SpeakyGiftKind kind in System.Enum.GetValues(typeof(SpeakyGiftKind)))
                text += GiftLine(new SpeakyGiftResult(kind, 3));
            return text;
        }
    }
}
