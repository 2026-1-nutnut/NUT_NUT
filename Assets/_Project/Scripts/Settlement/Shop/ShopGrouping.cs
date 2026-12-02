// 상점 목록에서 같은 아이템을 한 행으로 묶을지 정하는 한 곳.
// 지금은 항상 묶는다. 묶지 않을 아이템은 아이템 기획이 정해진 뒤 여기만 고친다.
public static class ShopGrouping
{
    public static bool CanGroup(ItemData item) => true;
}
