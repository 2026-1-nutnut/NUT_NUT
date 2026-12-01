using System;
using System.Collections.Generic;
using UnityEngine;

// 인트로 컷신(TownIntroCutscene)에서 순서대로 보여 줄 대사 목록.
// speaker를 비우면 이름표를 숨긴다. Notice는 전단지 문구처럼 화면 가운데 종이 카드에 크게 표시한다.
[CreateAssetMenu(menuName = "NutNut/Intro Dialogue Set", fileName = "IntroDialogue")]
public class IntroDialogueSet : ScriptableObject
{
    public enum LineStyle
    {
        Normal,
        Notice
    }

    [Serializable]
    public class Line
    {
        [Tooltip("이름표에 표시할 이름. 비우면 이름표를 숨긴다.")]
        [SerializeField] private string speaker;
        [SerializeField, TextArea(2, 6)] private string text;
        [SerializeField] private LineStyle style;

        public string Speaker => speaker;
        public string Text => text ?? string.Empty;
        public LineStyle Style => style;
    }

    [SerializeField] private List<Line> lines = new List<Line>();

    public IReadOnlyList<Line> Lines => lines;
}
