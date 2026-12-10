using System.Collections.Generic;
using UnityEngine;

// 꾸미기 화면에 보여 줄 아이템 목록(보이는 순서대로).
[CreateAssetMenu(fileName = "CosmeticCatalog", menuName = "NutNut/Cosmetic Catalog")]
public class CosmeticCatalog : ScriptableObject
{
    public List<CosmeticItemData> items = new List<CosmeticItemData>();
}
