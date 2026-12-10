using System;
using System.Collections.Generic;
using UnityEngine;

// 꾸미기 아이템 하나. 실제 모델이 있으면 prefab을, 없으면 기본 도형 조합(parts)을 다람쥐에 붙인다.
// 좌표는 부위 기준점(CosmeticWearer가 다람쥐 머리에서 잰 점) 기준이고, 1 = 기준 폭이다.
//   안경: 기준점 = 얼굴 앞면의 눈 높이 가운데, 1 = 그 높이의 얼굴 폭. +z가 얼굴 앞쪽.
//   모자: 기준점 = 머리 꼭대기 가운데, 1 = 머리 윗부분 폭. +y가 위.
[CreateAssetMenu(fileName = "NewCosmetic", menuName = "NutNut/Cosmetic Item")]
public class CosmeticItemData : ScriptableObject
{
    [Serializable]
    public class Part
    {
        public PrimitiveType shape = PrimitiveType.Cube;
        public Vector3 position;
        public Vector3 rotation;
        public Vector3 scale = Vector3.one;
        [Tooltip("알파가 1보다 작으면 반투명 재질로 그린다(안경알 등).")]
        public Color color = Color.white;
    }

    public string id;
    public string displayName;
    public CosmeticSlot slot;
    [Tooltip("목록에 보일 그림. 비워 두면 첫 부품 색으로 칸을 칠한다.")]
    public Sprite icon;
    [Tooltip("실제 모델. 있으면 parts 대신 이것을 붙인다(기준점 기준, 1 = 기준 폭 배율이 곱해진다).")]
    public GameObject prefab;
    [Tooltip("모델이 없을 때 쓰는 기본 도형 조합.")]
    public List<Part> parts = new List<Part>();
    [Tooltip("이 아이템만의 위치 보정(기준점 기준, 기준 폭 단위).")]
    public Vector3 offset;
    [Tooltip("이 아이템만의 크기 배율.")]
    [Min(0.01f)] public float scale = 1f;

    public Color SwatchColor => parts != null && parts.Count > 0 ? parts[0].color : Color.gray;
}
