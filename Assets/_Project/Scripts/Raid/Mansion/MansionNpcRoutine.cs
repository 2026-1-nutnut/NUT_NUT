using System;
using System.Collections.Generic;

[Flags]
internal enum MansionResident
{
    Grandfather = 1,
    Grandmother = 2,
    Son = 4,
    Family = Grandfather | Grandmother | Son
}

internal static class MansionNpcRoutine
{
    private const string SonActivityPrefix = "MansionSon/";

    private enum DoorUse
    {
        Shared,
        Private,
        Storage,
        QuietActivity
    }

    private readonly struct Room
    {
        public readonly string Name;
        public readonly MansionResident Residents;
        public readonly DoorUse Door;

        public Room(string name, MansionResident residents, DoorUse door = DoorUse.Shared)
        {
            Name = name;
            Residents = residents;
            Door = door;
        }
    }

    // RoomId values for the RoomZone components placed during mansion authoring.
    private static readonly Dictionary<string, Room> Rooms = new Dictionary<string, Room>(StringComparer.Ordinal)
    {
        ["1F_Foyer"] = new Room("현관", MansionResident.Son),
        ["1F_Hall"] = new Room("중앙 거실", MansionResident.Family),
        ["1F_GuestRoom"] = new Room("손님방", MansionResident.Son, DoorUse.Private),
        ["1F_GuestWC"] = new Room("손님 화장실", MansionResident.Son, DoorUse.Private),
        ["1F_MusicLounge"] = new Room("음악 감상실", MansionResident.Grandmother, DoorUse.QuietActivity),
        ["1F_Study"] = new Room("서재", MansionResident.Grandfather | MansionResident.Son, DoorUse.QuietActivity),
        ["1F_Pantry"] = new Room("식료품 보관실", MansionResident.Grandmother, DoorUse.Storage),
        ["1F_Kitchen"] = new Room("주방", MansionResident.Grandmother | MansionResident.Son),
        ["1F_Dining"] = new Room("식당", MansionResident.Family),
        ["1F_CaretakerBedroom"] = new Room("관리인 침실", MansionResident.Grandmother, DoorUse.Private),
        ["1F_ServiceWC"] = new Room("공용 화장실", MansionResident.Grandmother, DoorUse.Private),
        ["2F_SonBedroom"] = new Room("아들 침실", MansionResident.Son, DoorUse.Private),
        ["2F_FamilyLounge"] = new Room("가족 거실", MansionResident.Family),
        ["2F_RestorationWorkshop"] = new Room("복원 작업실", MansionResident.Grandfather, DoorUse.QuietActivity),
        ["2F_WorkshopStorage"] = new Room("작업실 창고", MansionResident.Grandfather, DoorUse.Storage),
        ["2F_Dressing"] = new Room("드레스룸", MansionResident.Grandmother, DoorUse.Private),
        ["2F_Bedroom"] = new Room("주인 침실", MansionResident.Grandfather | MansionResident.Grandmother, DoorUse.Private),
        ["2F_PrivateStorage"] = new Room("개인 보관실", MansionResident.Grandfather, DoorUse.Storage),
        ["2F_Collection"] = new Room("전시실", MansionResident.Grandfather),
        ["2F_Bathroom"] = new Room("욕실", MansionResident.Grandfather | MansionResident.Grandmother, DoorUse.Private),
        ["2F_Gallery"] = new Room("복도", MansionResident.Family)
    };

    private static readonly Dictionary<string, MansionResident> ActivityResidents =
        new Dictionary<string, MansionResident>(StringComparer.Ordinal)
        {
            ["Cook"] = MansionResident.Grandmother,
            ["WashingDish"] = MansionResident.Grandmother,
            ["SetTable"] = MansionResident.Grandmother | MansionResident.Son,
            ["ClearTable"] = MansionResident.Grandmother | MansionResident.Son,
            ["GatherPantryIngredients"] = MansionResident.Grandmother,
            ["PrepareMansionMeal"] = MansionResident.Grandmother,
            ["WashMansionDishes"] = MansionResident.Grandmother,
            ["SetBanquetTable"] = MansionResident.Grandmother,
            ["ListenToRecords"] = MansionResident.Grandmother,
            ["AdjustJewelry"] = MansionResident.Grandmother,
            ["WashAtVanity"] = MansionResident.Grandmother,
            ["SipAfternoonTea"] = MansionResident.Grandmother,
            ["FoldHouseholdLinen"] = MansionResident.Grandmother,
            ["Papers"] = MansionResident.Grandfather | MansionResident.Son,
            ["Work"] = MansionResident.Son,
            ["Computer"] = MansionResident.Son
        };

    internal static bool Allows(MansionResident resident, ActivitySpot spot)
    {
        if (spot == null || !spot.isActiveAndEnabled || !TryGetRoom(spot.Room, out var room) ||
            (room.Residents & resident) == 0)
            return false;

        string activityId = spot.ActivityId;
        if (string.IsNullOrEmpty(activityId)) return false;
        if (activityId.StartsWith(SonActivityPrefix, StringComparison.Ordinal))
            return resident == MansionResident.Son;

        return !ActivityResidents.TryGetValue(activityId, out var residents) || (residents & resident) != 0;
    }

    internal static DoorPolicy? DoorAfterPassage(RoomZone from, RoomZone to, ActivitySpot target)
    {
        bool knowsFrom = TryGetRoom(from, out var departure);
        bool knowsTo = TryGetRoom(to, out var arrival);

        if (departure.Door is DoorUse.Private or DoorUse.Storage || arrival.Door == DoorUse.Private)
            return DoorPolicy.Close;

        if (arrival.Door == DoorUse.QuietActivity && target != null && target.Room == to)
            return DoorPolicy.Close;

        if ((!knowsFrom && from != null) || (!knowsTo && to != null))
            return null; // Keep the authored RoomZone settings for an unrecognized room.

        return knowsFrom || knowsTo ? DoorPolicy.LeaveOpen : null;
    }

    private static bool TryGetRoom(RoomZone zone, out Room room)
    {
        room = default;
        return zone != null && !string.IsNullOrEmpty(zone.RoomId) && Rooms.TryGetValue(zone.RoomId, out room);
    }

    internal static string RoomName(RoomZone room)
    {
        if (room == null || string.IsNullOrEmpty(room.RoomId)) return null;
        var name = TryGetRoom(room, out var definition) ? definition.Name : room.RoomId;
        return $"{room.Floor}층 {name}";
    }

    internal static string ActivityName(string id) =>
        (id != null && id.StartsWith(SonActivityPrefix, StringComparison.Ordinal)
            ? id.Substring(SonActivityPrefix.Length) : id) switch
    {
        "Sleep" => "잠자기",
        "Cook" or "PrepareMansionMeal" => "요리",
        "WashingDish" or "WashMansionDishes" => "설거지",
        "Eat" => "식사",
        "SetTable" or "SetBanquetTable" => "식탁 차리기",
        "ClearTable" => "식탁 정리",
        "CollectIngredients" or "GatherPantryIngredients" => "재료 꺼내기",
        "OpenFridge" => "냉장고 확인",
        "Coffee" => "커피 마시기",
        "DrinkWater" => "물 마시기",
        "ReadOnSofa" or "Read" => "독서",
        "SofaNap" => "소파에서 쉬기",
        "ListenMusic" or "ListenToRecords" => "음악 감상",
        "Work" or "Computer" => "개인 업무",
        "Papers" => "서류 정리",
        "Tools" or "RestoreArtwork" => "작품 손질",
        "CollectTools" => "복원 도구 정리",
        "LookDisplay" or "InspectArtwork" => "전시품 확인",
        "CheckCollection" => "소장품 확인",
        "RecordRestoration" => "복원 기록 작성",
        "Laundry" or "ChangeLinen" => "침구 정리",
        "MakeBed" => "침대 정리",
        "Wardrobe" => "옷 정리",
        "AdjustJewelry" => "장신구 매만지기",
        "SipAfternoonTea" => "차 마시기",
        "FoldHouseholdLinen" => "수건 개기",
        "WashFace" => "세면",
        "WashHands" or "WashAtVanity" => "손 씻기",
        "Toilet" => "화장실 이용",
        "AirGuestRoom" => "손님방 환기",
        "ChangeTowels" => "수건 교체",
        "CheckMail" => "우편 확인",
        "CheckFrontDoor" => "현관문 확인",
        "CloseCurtains" => "커튼 닫기",
        _ => id
    };
}
