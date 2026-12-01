using System;
using System.Collections.Generic;
using UnityEngine;

// 튜토리얼 대화 데이터: 앞 대사 → 선택지(각 선택지 뒤에 붙는 대사) → 뒤 대사.
// 괄호로 감싼 지문(예: "(먼 곳을 보며)")은 대화창에서 기울임 + 흐린 색으로 표시된다.
[CreateAssetMenu(menuName = "NutNut/Tutorial Dialogue Set", fileName = "TutorialDialogue")]
public class TutorialDialogueSet : ScriptableObject
{
    [Serializable]
    public class Line
    {
        [Tooltip("이름표에 표시할 이름. 비우면 이름표를 숨긴다.")]
        [SerializeField] private string speaker;
        [SerializeField, TextArea(2, 6)] private string text;

        public string Speaker => speaker;
        public string Text => text ?? string.Empty;
    }

    [Serializable]
    public class Choice
    {
        [Tooltip("선택지 버튼에 표시할 문구.")]
        [SerializeField] private string label;
        [Tooltip("이 선택지를 고르면 뒤 대사 전에 이어지는 대사. 비워도 된다.")]
        [SerializeField] private List<Line> lines = new List<Line>();

        public string Label => label ?? string.Empty;
        public IReadOnlyList<Line> Lines => lines;
    }

    [SerializeField] private List<Line> before = new List<Line>();
    [Tooltip("비우면 선택지 없이 앞 대사 → 뒤 대사로 이어진다.")]
    [SerializeField] private List<Choice> choices = new List<Choice>();
    [SerializeField] private List<Line> after = new List<Line>();

    public IReadOnlyList<Line> Before => before;
    public IReadOnlyList<Choice> Choices => choices;
    public IReadOnlyList<Line> After => after;
}
