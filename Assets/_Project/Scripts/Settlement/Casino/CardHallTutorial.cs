using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class TownCardHall
{
    private readonly struct Lesson
    {
        internal readonly string Title, Instructions, Example;

        internal Lesson(string title, string instructions, string example)
        {
            Title = title;
            Instructions = instructions;
            Example = example;
        }
    }

    private static readonly Lesson[] PokerLessons =
    {
        new("내 카드 두 장 살펴보기",
            "‘카드 받기’를 눌러 판을 시작하세요. 하루 세 판, 한 판에 최대 500개까지 겁니다.\n우클릭을 길게 눌러 손패 두 장과 테이블 가운데 공용 카드를 살펴보세요.",
            "Q가 두 장이면 원 페어로 시작합니다."),
        new("내 차례에 베팅하기",
            "판을 포기하면 폴드(1), 같은 금액을 맞추면 콜(2)입니다.\n맞출 금액이 없으면 체크(2)하세요. 더 걸려면 ↑↓로 금액을 정하고\n레이즈(3)를 누르세요. Shift를 함께 누르면 5개씩 조절합니다.",
            "내가 2개를 냈고 상대가 6개를 냈다면, 콜에 필요한 도토리는 4개입니다."),
        new("공용 카드로 다섯 장 조합하기",
            "테이블 가운데에 공용 카드가 3장, 1장, 1장 순서로 열립니다.\n손패와 공용 카드 일곱 장 중 가장 강한 다섯 장이 내 최종 패입니다.",
            "손에 Q 두 장을 들고 있을 때 공용 카드에 Q가 나오면 트리플이 됩니다."),
        new("팟 가져가기",
            "상대가 모두 폴드하면 팟을 받습니다. 둘 이상 남으면 패를 공개해\n가장 강한 사람이 이기고, 동률이면 나눠 갖습니다.\n콜이 성립한 금액에서 평균 10%를 떼고, 미콜 금액은 돌려줍니다.",
            "베팅 100개가 모두 성립했다면 승자에게 돌아가는 도토리는 90개입니다.")
    };

    private static readonly Lesson[] SlotLessons =
    {
        new("한 번에 걸 도토리 정하기",
            "오른쪽 아래 ‘1회 베팅’에 1~500개를 입력하고 Enter를 누르세요.\n하루 한 라운드에 다섯 번 돌릴 수 있고, 금액은 매번 바꿀 수 있어요.",
            "1회 베팅이 2개라면 레버를 한 번 당길 때 도토리 2개가 들어갑니다."),
        new("레버 당기기",
            "화면의 레버나 ‘레버 당기기’를 누르세요. Space로도 돌릴 수 있습니다.\n릴 다섯 개가 멈추면 당첨된 줄과 이번 회전의 지급액을 확인하세요.",
            "다섯 번 중 한 번을 돌리면 이번 라운드에 네 번이 남습니다."),
        new("당첨선 읽기",
            "같은 기호가 가로·세로·대각선으로 세 개 이상 이어지면 당첨입니다.\n여러 줄의 배당을 더한 뒤 평균 10%의 수수료를 뗍니다.\n‘배당표’ 또는 Tab을 눌러 기호별 배수를 볼 수 있어요.",
            "세로로 도토리 세 개가 맞으면 수수료를 떼기 전 배당은 베팅액의 2배입니다."),
        new("세 라운드의 목표 채우기",
            "다섯 번을 돌린 뒤 라운드를 마치고 다음 날 다시 오세요. 남긴 회전은 이월되지 않아요.\n세 라운드 뒤 ‘기한 결산’을 눌러 누적 당첨 목표를 채웠는지 확인하세요.",
            "첫 기한의 목표는 누적 당첨 36개입니다. 현재 합계는 왼쪽 위에 표시됩니다.")
    };

    private int lessonIndex = -1;
    private int tutorialDismissedFrame = -1;
    private float tutorialOpenedAt;
    private bool TutorialOpen => lessonIndex >= 0;
    private Lesson[] Lessons => table == Table.Poker ? PokerLessons : SlotLessons;

    private string TutorialSeenKey =>
        "nutnut.casino.tutorial." + (GameSaveSync.DemoMode ? "demo" : PlayerPrefs.GetString("nutnut.save.profile", "guest")) +
        (table == Table.Poker ? ".holdem" : ".slots");

    private bool TutorialSeen => GameSaveSync.DemoMode
        ? GameSaveSync.HasSeenDemoTutorial(TutorialSeenKey)
        : PlayerPrefs.HasKey(TutorialSeenKey);

    private void OpenTutorial()
    {
        lessonIndex = 0;
        tutorialOpenedAt = Time.unscaledTime;
        editingStake = false;
        peek = false;
        pointerFrame = -1;
    }

    private void DismissTutorial()
    {
        if (GameSaveSync.DemoMode) GameSaveSync.MarkDemoTutorialSeen(TutorialSeenKey);
        else if (!TutorialSeen)
        {
            PlayerPrefs.SetInt(TutorialSeenKey, 1);
            PlayerPrefs.Save();
        }
        float pausedFor = Time.unscaledTime - tutorialOpenedAt;
        if (table == Table.Poker) nextAction += pausedFor;
        else if (spinning) spinAt += pausedFor;
        else landedAt += pausedFor;
        lessonIndex = -1;
        tutorialDismissedFrame = Time.frameCount;
        pointerFrame = -1;
    }

    private void NextLesson()
    {
        if (lessonIndex + 1 == Lessons.Length) DismissTutorial();
        else lessonIndex++;
        pointerFrame = -1;
    }

    private void HandleTutorialKeys()
    {
        var key = Keyboard.current;
        if (key == null) return;
        if (key.escapeKey.wasPressedThisFrame) DismissTutorial();
        else if (key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame ||
                 key.rightArrowKey.wasPressedThisFrame) NextLesson();
        else if (key.leftArrowKey.wasPressedThisFrame && lessonIndex > 0)
        {
            lessonIndex--;
            pointerFrame = -1;
        }
    }

    private void DrawTutorial()
    {
        var lesson = Lessons[lessonIndex];
        const float x = 24, w = 620, h = 224;
        float y = uiHeight - h - 20;
        Surface(x, y, w, h, Cream);
        string game = table == Table.Poker ? "홀덤" : "슬롯머신";
        Label(x+20, y+10, 290, 24, $"{game} 도움말   {lessonIndex+1} / {Lessons.Length}", 15, Leather);
        Label(x+20, y+36, w-40, 32, lesson.Title, 24, Ink, TextAnchor.MiddleLeft, true);
        if (table == Table.Poker && (lessonIndex == 0 || lessonIndex == 2) && cardPrint)
        {
            PrintedCard(x+w-112, y+9, 10);
            PrintedCard(x+w-64, y+9, 23);
            if (lessonIndex == 2) PrintedCard(x+w-172, y+9, 36);
        }
        if (table == Table.Slots && lessonIndex == 2 && reelPrint)
        {
            // The first three stops of the first strip are the vertical acorn triple.
            GUI.DrawTextureWithTexCoords(new Rect(x+w-48,y+8,22,60), reelPrint.mainTexture,
                new Rect(0f,1f-3f/AcornSlotRun.StripLength,1f/AcornSlotRun.Columns,3f/AcornSlotRun.StripLength));
        }
        Label(x+20, y+68, w-40, 62, lesson.Instructions, 16, Ink);
        Surface(x+16, y+132, w-32, 32, Tan);
        Label(x+26, y+132, w-52, 32, lesson.Example, 14, Ink);
        if (ActionButton(x+16, y+176, 100, "닫기")) { DismissTutorial(); return; }
        if (ActionButton(x+w-222, y+176, 84, "이전", false, lessonIndex > 0)) lessonIndex--;
        bool last = lessonIndex == Lessons.Length-1;
        if (ActionButton(x+w-130, y+176, 114, last ? "마치기" : "다음", true)) NextLesson();
    }
}
