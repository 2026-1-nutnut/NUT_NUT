# ?‘ì—… ì§€?œì„œ (Kiro ??Codex) ??ì´ëª… 1ì£¼ì°¨ Step 2: ?¸ë²¤? ë¦¬ UI ê¸°ë³¸ ?€

## Issue ë²ˆí˜¸ / ëª©í‘œ
- Issue: #35
- ëª©í‘œ: Step 1?ì„œ ë§Œë“  `GridInventory`/`PlayerInventory` ì½”ì–´ ?„ì— ?¸ë²¤? ë¦¬ UI ê¸°ë³¸ ?€??ë§Œë“ ?? ê°€ë°?ê·¸ë¦¬??UI, ë³¼ì£¼ë¨¸ë‹ˆ ?¬ë¡¯, ?„í† ë¦??œì‹œ, I ??? ê???êµ¬í˜„?˜ê³ , `PlayerInventory`ë¥?`InventoryProvider`???±ë¡/?´ì œ?œë‹¤. UI???Œë“œë°•ìŠ¤?ì„œ Playë¡?ê²€ì¦í•œ?? ?¬ë¡¯ ? íƒÂ·hoverÂ·?œë˜ê·¸Â·íšŒ?„Â·ì •????Step 3 ?´í›„ ê¸°ëŠ¥?€ ?¬í•¨?˜ì? ?ŠëŠ”??
- ?„ì²´ ?¨ê³„?? `Docs/Handoffs/week1-dev-roadmap.md`

## ?‘ì—… ë¸Œëœì¹?/ ê¸°ì? ì»¤ë°‹
- ?‘ì—… ë¸Œëœì¹? `dev/Inventory`
- ê¸°ì? ì»¤ë°‹(base): `origin/develop` @ `09f98e1` (PR #34 ë³‘í•©, ?¬ì›… Step 2 ì¹´ë©”???¬í•¨)
- Step 1 ì»¤ë°‹: `0db6e8219fd14bf177fbbf1ef212d240399a9669` (?´ë? dev/Inventory??ì¡´ì¬)

## ?˜ì • ê°€?¥í•œ ë²”ìœ„
- ?Œì¼:
  - `Assets/_Project/Scripts/Inventory/` (ê¸°ì¡´ Step 1 ?Œì¼ ?¬í•¨)
  - `Assets/_Project/Scripts/UI/Inventory/` (? ê·œ)
- ??
  - `Assets/_Project/Scenes/Sandbox/Sandbox_Inventory.unity` (ê¸°ì¡´, ?•ì¸??
- ?„ë¦¬??
  - `Assets/_Project/Prefabs/UI/InventoryPanel.prefab` (? ê·œ)
  - `Assets/_Project/Prefabs/UI/BagSlot.prefab` (? ê·œ)

## ê´€??API / ? í–‰ ?‘ì—…
- ê´€??ê³µí†µ API (?½ê¸° ?„ìš©, ?˜ì • ê¸ˆì?):
  - `Assets/_Project/Scripts/Core/Inventory/IInventory.cs`
  - `Assets/_Project/Scripts/Core/Inventory/InventoryProvider.cs`
  - `Assets/_Project/Scripts/Core/Items/ItemData.cs`
- ? í–‰ ?‘ì—…(?˜ì¡´):
  - ì´ëª… Step 1 (Issue #15, ì»¤ë°‹ `0db6e82`): `GridInventory`, `PlayerInventory`, `InventoryPlacement` ??dev/Inventory???´ë? ?ˆìŒ. develop ë³‘í•© ?„ì´ë¯€ë¡?Step 1 ì½”ë“œê°€ ?†ìœ¼ë©??‘ì—…?˜ì? ë§ê³  ë³´ê³ ?œë‹¤.
  - SM-2 InventoryProvider (PR #26, develop ë³‘í•© ?„ë£Œ): `InventoryProvider.Register` / `Unregister` / `OnCurrentChanged`
  - **develop ë°˜ì˜ ???„ë˜ ?Œì¼???†ìœ¼ë©??‘ì—… ?œì‘?˜ì? ë§ê³  Issue ?“ê?ë¡?ë³´ê³ ?œë‹¤:**
    - `Assets/_Project/Scripts/Core/Inventory/IInventory.cs`
    - `Assets/_Project/Scripts/Core/Inventory/InventoryProvider.cs`
    - `Assets/_Project/Scripts/Inventory/GridInventory.cs`
    - `Assets/_Project/Scripts/Inventory/PlayerInventory.cs`

## êµ¬í˜„ ë²”ìœ„

### ?´ì•¼ ??ê²?
#### 1. PlayerInventory ??InventoryProvider ?±ë¡/?´ì œ ?°ê²°
- `PlayerInventory.Awake()`?ì„œ `InventoryProvider.Register(this)` ?¸ì¶œ.
- `PlayerInventory.OnDestroy()`?ì„œ `InventoryProvider.Unregister(this)` ?¸ì¶œ.
- ??ê°?? ì?(`DontDestroyOnLoad`)??SM-3?ì„œ ì²˜ë¦¬?œë‹¤. ???¨ê³„?ì„œ??ì¶”ê??˜ì? ?ŠëŠ”??

#### 2. UI ?¤í¬ë¦½íŠ¸ ??`Assets/_Project/Scripts/UI/Inventory/`
- **`InventoryUI`** (`MonoBehaviour`):
  - ?¸ìŠ¤?™í„° ì°¸ì¡°: `PlayerInventory playerInventory` (?¬ì˜ PlayerInventory ì§ì ‘ ? ë‹¹. InventoryProvider.OnCurrentChangedë¥??µí•œ ?™ì  ?°ê²°?€ Step 3 ?´í›„ ???µí•© ???œë‹¤).
  - `OnEnable` / `OnDisable`?ì„œ `playerInventory.OnInventoryChanged` êµ¬ë…/?´ì œ.
  - `Refresh()`: ê°€ë°?ê·¸ë¦¬?? ë³¼ì£¼ë¨¸ë‹ˆ, ?„í† ë¦??œì‹œë¥??„ì¬ ?¸ë²¤? ë¦¬ ?íƒœë¡?ê°±ì‹ .
  - ì´ˆê¸°????`Refresh()` ?¸ì¶œ.
- **`BagGridUI`** (`MonoBehaviour`):
  - `PlayerInventory.BagWidth`, `BagHeight`ë¡?ê²©ì ?¬ê¸°ë¥?ê²°ì •?œë‹¤ (?˜ë“œì½”ë”© ê¸ˆì?).
  - `PlayerInventory.Placements`ë¥??œíšŒ??ê°??¬ë¡¯ ?´ë?ì§€ë¥??ìœ  ?¬ë????°ë¼ ?‰ìƒ êµ¬ë¶„.
  - ?ìœ ??ì¹¸ì? `ItemData.name`???¬ë¡¯???ìŠ¤?¸ë¡œ ?œì‹œ(1ì°?êµ¬í˜„, ?„ì´ì½˜ì? Step 3 ?´í›„).
  - ?¬ë¡¯ ?„ë¦¬??`BagSlot.prefab`)??ê·¸ë¦¬?œì— ?™ì  ?ì„±. ??ë¡œë“œë§ˆë‹¤ ?¬ìƒ?±í•œ??
- **`PouchSlotUI`** (`MonoBehaviour`):
  - `PlayerInventory.GetPouch()`ê°€ null?´ë©´ ë¹??¬ë¡¯ ?œì‹œ, ?„ì´?œì´ ?ˆìœ¼ë©?`ItemData.name` ?ìŠ¤???œì‹œ.
- **`AcornDisplayUI`** (`MonoBehaviour`):
  - `PlayerInventory.Acorns` ê°’ì„ ?ìŠ¤?¸ë¡œ ?œì‹œ. ?¬ë§·: `"?Œ° {0}"`
- **`InventoryToggle`** (`MonoBehaviour`):
  - ??Input System(`InputSystem_Actions.inputactions`)??ê¸°ì¡´ ?¡ì…˜???¬ìš©?œë‹¤. ë³„ë„ InputAction ?Œì¼ ì¶”ê? ê¸ˆì?. ?í•©??ê¸°ì¡´ ?¡ì…˜???†ìœ¼ë©?**SMê³??©ì˜ ??* ì¶”ê??˜ë©° ???¨ê³„?ì„œ???˜ë“œì½”ë”© ?€??ì½”ë“œ??TODO ì£¼ì„???¨ê¸´??
  - ?¤ìš©???€?? `Keyboard.current.iKey.wasPressedThisFrame`?¼ë¡œ ?„ì‹œ êµ¬í˜„?˜ê³  TODO ?œì‹œ. ??Input System APIë¥??°ë?ë¡?`UnityEngine.Input` ?¬ìš© ê¸ˆì?.
  - I ?¤ë? ?„ë¥´ë©?`InventoryPanel` GameObjectë¥?? ê?(`SetActive`).
  - ê²Œì„ ?œì‘ ???¸ë²¤? ë¦¬ ?¨ë„?€ ë¹„í™œ???íƒœë¡??œì‘?œë‹¤.

#### 3. ?„ë¦¬??- **`InventoryPanel.prefab`** (`Assets/_Project/Prefabs/UI/`):
  - Canvas ?˜ìœ„??ë°°ì¹˜(?¬ì˜ World Space ?ëŠ” Screen Space Overlay ??1ì°?êµ¬í˜„?€ Screen Space Overlay).
  - BagGridUI, PouchSlotUI, AcornDisplayUI, InventoryToggle ì»´í¬?ŒíŠ¸ë¥?ê°–ëŠ”??
  - 1ì°?êµ¬í˜„?€ Unity UI ê¸°ë³¸ ?”ì†Œ(Panel, Text, Image)ë¡?ë§Œë“ ?? ?„ì‹œ UI ?”ì†Œ ?´ë¦„??`TEMP` ?œì‹œ.
- **`BagSlot.prefab`** (`Assets/_Project/Prefabs/UI/`):
  - Image(ë°°ê²½) + Text(?„ì´???´ë¦„) êµ¬ì¡°.

#### 4. Sandbox ??ë°°ì¹˜
- `Sandbox_Inventory.unity`??`InventoryPanel` ?„ë¦¬???¸ìŠ¤?´ìŠ¤ë¥?ë°°ì¹˜?˜ê³  `InventoryUI.playerInventory`???¬ì˜ `PlayerInventory`ë¥??°ê²°?œë‹¤.
- ê¸°ì¡´ Step 1 ?¤ë¸Œ?íŠ¸(PlayerInventory 3ê°? InventoryDebugHarness_TEMP)??ê·¸ë?ë¡?? ì??œë‹¤.
- ?¬ì— EventSystem???†ìœ¼ë©?ê³µìš© ?„ë¦¬??`Prefabs/Common/EventSystem`??ì¶”ê??œë‹¤.

### ?˜ì? ë§ì•„????ê²?(ë²”ìœ„ ë°?
- ?¬ë¡¯ ? íƒ, ?´ë¦­, hover ?¸ë??•ë³´, ?œë˜ê·? ?„ì´???Œì „, ?•ë ¬ (Step 3+)
- ?„ì´???„ì´ì½??œì‹œ (Step 3+)
- ?€??ë¶ˆëŸ¬?¤ê¸°, ??ê°?ì§€??DontDestroyOnLoad)
- `InventoryProvider.OnCurrentChanged` ê¸°ë°˜???™ì  ?¸ë²¤? ë¦¬ êµì²´ (???µí•© ??
- `Assets/_Project/Scripts/Core/` ?˜ì • (IInventory, InventoryProvider ?œê·¸?ˆì²˜ ë³€ê²??¬í•¨)
- ?¤ë¥¸ ?´ë‹¹ ?´ë”/??`02_HouseRaid`, `03_Settlement`, Scripts/Player, Scripts/Settlement ?? ?˜ì •
- `Assets/InputSystem_Actions.inputactions`, `ProjectSettings`, `Packages/manifest.json` ë³€ê²?- ë¬¸ì„œ ?Œì¼ ì»¤ë°‹ (Kiro ?´ë‹¹)

## ?„ë£Œ ê¸°ì? / ê²€ì¦?ë°©ë²•
- ?„ë£Œ ê¸°ì?:
  1. `Sandbox_Inventory.unity`?ì„œ Play ??InventoryPanel??ë¹„í™œ???íƒœë¡??œì‘?œë‹¤.
  2. I ?¤ë? ?„ë¥´ë©?InventoryPanel???œì‹œ?˜ê³  ?¤ì‹œ ?„ë¥´ë©??¨ê²¨ì§„ë‹¤.
  3. ê°€ë°?ê·¸ë¦¬?œê? `PlayerInventory.BagWidth Ã— BagHeight` ?¬ê¸°ë¡??Œë”ë§ëœ??
  4. `InventoryDebugHarness_TEMP`ë¡??„ì´??ì¶”ê? ??ê·¸ë¦¬???¬ë¡¯??ë°˜ì˜?œë‹¤(Refresh ?¸ì¶œ ?ëŠ” ?´ë²¤???°ë™ ?•ì¸).
  5. ë³¼ì£¼ë¨¸ë‹ˆ ?¬ë¡¯??ë¹„ì–´?ˆì„ ??ë¹??œì‹œ, ?„ì´??ì¶”ê? ???´ë¦„ ?œì‹œ.
  6. ?„í† ë¦?UIê°€ `Acorns` ê°’ì„ ?¬ë°”ë¥´ê²Œ ?œì‹œ?œë‹¤.
  7. `InventoryProvider.Current`ê°€ Play ?œì‘ ??PlayerInventory ?¸ìŠ¤?´ìŠ¤?€ ê°™ë‹¤.
  8. `PlayerInventory.OnDestroy` ??`InventoryProvider.Current`ê°€ null???œë‹¤(?ë””?°ì—??Stop ???•ì¸).
  9. ì½˜ì†”???¤ë¥˜Â·ê²½ê³ ê°€ ?†ë‹¤(?¸ë? ?¨í‚¤ì§€ Unity ê²€???¸ë±???ˆì™¸ ??Step 1?ì„œ ?´ë? ê´€ì°°ëœ Unity ?˜ê²½ ?´ìŠˆ ?œì™¸).

- ê²€ì¦?ë°©ë²•:
  - `Sandbox_Inventory.unity`?ì„œ ?ë””??Play. CLI ì»´íŒŒ?¼ë§Œ?¼ë¡œ ?™ì‘ ê²€ì¦?ë³´ê³  ê¸ˆì?.
  - ?„ë£Œ ê¸°ì? 1~9ë¥?ê°ê° ?•ì¸?˜ê³  ê²°ê³¼ ë¡œê·¸ ?ëŠ” ?¤í¬ë¦°ìƒ·??ë³´ê³ ?œì— ì²¨ë??œë‹¤.
  - `InventoryProvider.Current` ?•ì¸?€ MCP `execute_code` ?ëŠ” ì½˜ì†” ë¡œê·¸ë¡?ê²€ì¦í•œ??

## SM ê²°ì •???„ìš”????ª©
- ? ê? ??InputAction ë°”ì¸?? `InputSystem_Actions.inputactions`??"Inventory" ?¡ì…˜??ì¶”ê??´ì•¼ ?˜ëŠ” ê²½ìš° SM ?©ì˜ ?„ìš”. ?©ì˜ ?„ì—??`Keyboard.current.iKey.wasPressedThisFrame` ?„ì‹œ êµ¬í˜„ + TODO ì£¼ì„?¼ë¡œ ì§„í–‰?œë‹¤.
- UI ?ˆì´?„ì›ƒ ?¸ë? ?”ì?¸ì? Step 3 ?´í›„ ê²°ì • ?ˆì •. 1ì°?êµ¬í˜„?€ ê¸°ëŠ¥ ?•ì¸??ì§‘ì¤‘?œë‹¤.

## ?ì…‹(ëª¨ë¸Â·?ìŠ¤ì²˜Â·ë¨¸?°ë¦¬?? ì²˜ë¦¬
- 1ì°?êµ¬í˜„?€ Unity ê¸°ë³¸ UI ?”ì†Œ(Panel, Text, Image, ê¸°ë³¸ Sprite)ë¡?ë§Œë“ ??
- ?„ì‹œ UI ?¤ë¸Œ?íŠ¸ ?´ë¦„??TEMP ?œì‹œ (?? `AcornDisplay_TEMP_Text`).
- ?¸í˜•(ë¹„ì£¼?? ?¤ë¸Œ?íŠ¸ë¥?ë¡œì§ GameObject???ì‹?¼ë¡œ ë¶„ë¦¬???˜ì¤‘??êµì²´ ê°€?¥í•˜ê²??œë‹¤.
- ?„ì´???„ì´ì½˜ì? Step 3 ?´í›„??ì¶”ê??˜ë?ë¡????¨ê³„?ì„œ???ìŠ¤?¸ë§Œ ?¬ìš©?œë‹¤.
- ?¤ì œ UI ?„íŠ¸(?¤í”„?¼ì´?? ?°íŠ¸ ?? ì¶”ê???ë³„ë„ ?‘ì—…?¼ë¡œ ë¶„ë¦¬?œë‹¤.

## Step 1 PR ê´€ê³?ë°?Step 2 ?œì‘ ?„ì œ
- Step 1(`dev/Inventory` @ `0db6e82`)?€ **develop??ë¯¸ë³‘??* ?íƒœ?? Step 2 PR??develop ?€?ìœ¼ë¡?ë§Œë“¤?? SM??Step 1 PR??ë¨¼ì? ê²€? Â·ë³‘?©í•œ ??Step 2 PR??ë³‘í•©?˜ëŠ” ?œì„œë¡?ì§„í–‰?œë‹¤.
- Codex??`dev/Inventory`?ì„œ Step 1 ì½”ë“œ ?„ì— ë°”ë¡œ ?´ì–´???‘ì—…?œë‹¤. ë³„ë„ ë¸Œëœì¹?ë¶„ê¸° ?†ì´ `dev/Inventory` ê³„ì† ?¬ìš©.
- develop ìµœì‹ ??`dev/Inventory`??merge????Step 1 ?Œì¼???ˆëŠ”ì§€ ?•ì¸?˜ê³  ?œì‘?œë‹¤. ?†ìœ¼ë©?Issue ?“ê?ë¡?ë³´ê³ ?œë‹¤.
- Step 2 PR?€ develop ?€?ìœ¼ë¡?ë§Œë“ ?? SM??Step 1 PR ??Step 2 PR ?œì„œë¡?ë³‘í•©?œë‹¤.

---

## Codex ë³µì‚¬???„ë¡¬?„íŠ¸
?„ë˜ ë¸”ë¡??ê·¸ë?ë¡?Codex??ë¶™ì—¬?£ì–´ ?‘ì—…??ì§€?œí•œ?? (ì§€?œì„œ ?´ìš©ê³??™ê¸°??? ì?)

```
NutNut ?„ë¡œ?íŠ¸ ì´ëª… 1ì£¼ì°¨ Step 2(?¸ë²¤? ë¦¬ UI ê¸°ë³¸ ?€) ?‘ì—…??ì§„í–‰?´ì¤˜.

[ë¨¼ì? ?½ì„ ê²?
- AGENTS.md
- GitHub Issue #35 ë³¸ë¬¸ê³?ìµœì‹  ?“ê?
- Docs/Handoffs/week1-chongmyeong-step2-inventory-ui.md
- Docs/Handoffs/week1-dev-roadmap.md

[?‘ì—… ë¸Œëœì¹?- ?œì‘ ??develop ë°˜ì˜ ?„ìˆ˜]
- dev/Inventory ?ì„œ ?‘ì—…:
    git checkout dev/Inventory
    git fetch origin
    git merge origin/develop
- ë³‘í•© ???„ë˜ ?Œì¼???ˆëŠ”ì§€ ?•ì¸. ?˜ë‚˜?¼ë„ ?†ìœ¼ë©??‘ì—…?˜ì? ë§ê³  Issue #35 ?“ê?ë¡?ë³´ê³ ?œë‹¤:
  - Assets/_Project/Scripts/Core/Inventory/IInventory.cs
  - Assets/_Project/Scripts/Core/Inventory/InventoryProvider.cs
  - Assets/_Project/Scripts/Inventory/GridInventory.cs
  - Assets/_Project/Scripts/Inventory/PlayerInventory.cs

[????

1. PlayerInventory.cs ?˜ì • ??InventoryProvider ?±ë¡/?´ì œ ì¶”ê?:
   - Awake(): InventoryProvider.Register(this) ì¶”ê?
   - OnDestroy() ? ê·œ: InventoryProvider.Unregister(this)
   - DontDestroyOnLoad??ì¶”ê??˜ì? ?ŠëŠ”??(SM-3 ?´ë‹¹)

2. Assets/_Project/Scripts/UI/Inventory/ ??? ê·œ ?¤í¬ë¦½íŠ¸ ?‘ì„±:
   - InventoryUI: playerInventory ?¸ìŠ¤?™í„° ì°¸ì¡°, OnInventoryChanged êµ¬ë…/?´ì œ, Refresh() êµ¬í˜„
   - BagGridUI: BagWidthÃ—BagHeight ê²©ì, Placements ?œíšŒ???ìœ  ì¹??‰ìƒ+?´ë¦„ ?œì‹œ, BagSlot.prefab ?™ì  ?ì„±
   - PouchSlotUI: GetPouch() null ?¬ë?ë¡?ë¹??´ë¦„ ?œì‹œ
   - AcornDisplayUI: Acorns ê°?"?Œ° {0}" ?¬ë§· ?ìŠ¤??   - InventoryToggle: I ???„ë? ??InventoryPanel SetActive ? ê?.
     ?…ë ¥?€ Keyboard.current.iKey.wasPressedThisFrame ?¬ìš©(??Input System).
     UnityEngine.Input ?¬ìš© ê¸ˆì?. ê¸°ì¡´ InputActionê³??°ê²°??ê¸°íšŒê°€ ?ê¸°ë©?TODO ì£¼ì„ ?¨ê?.
     ê²Œì„ ?œì‘ ???¨ë„ ë¹„í™œ??

3. ?„ë¦¬???ì„±:
   - Assets/_Project/Prefabs/UI/InventoryPanel.prefab:
     Canvas(Screen Space Overlay) ?˜ìœ„, InventoryUI + BagGridUI + PouchSlotUI + AcornDisplayUI + InventoryToggle ì»´í¬?ŒíŠ¸
   - Assets/_Project/Prefabs/UI/BagSlot.prefab:
     Image(ë°°ê²½) + Text(?„ì´???´ë¦„) êµ¬ì¡°

4. Sandbox_Inventory.unity ë°°ì¹˜:
   - InventoryPanel ?„ë¦¬???¸ìŠ¤?´ìŠ¤ ì¶”ê?
   - InventoryUI.playerInventory???¬ì˜ PlayerInventory ?°ê²°
   - EventSystem ?†ìœ¼ë©?Prefabs/Common/EventSystem ê³µìš© ?„ë¦¬??ì¶”ê?
   - ê¸°ì¡´ Step 1 ?¤ë¸Œ?íŠ¸(PlayerInventory 3ê°? InventoryDebugHarness_TEMP) ? ì?

[ë²”ìœ„ ë°?
- ?¬ë¡¯ ? íƒ/?´ë¦­/hover/?œë˜ê·??Œì „/?•ë ¬/?„ì´ì½?(Step 3+)
- ?€??ë¶ˆëŸ¬?¤ê¸°, DontDestroyOnLoad (SM-3)
- InventoryProvider.OnCurrentChanged ê¸°ë°˜ ?™ì  êµì²´ (???µí•© ??
- Core ?˜ì • ê¸ˆì? (IInventory, InventoryProvider ?œê·¸?ˆì²˜ ë³€ê²??¬í•¨)
- ?¤ë¥¸ ?´ë‹¹ ?´ë”/??Player, Settlement, 02_HouseRaid, 03_Settlement) ?˜ì • ê¸ˆì?
- InputSystem_Actions.inputactions, ProjectSettings, Packages ë³€ê²?ê¸ˆì?
- ë¬¸ì„œ ?Œì¼ ì»¤ë°‹ ê¸ˆì? (Kiro ?´ë‹¹)

[?„ë£Œ ê¸°ì? / ê²€ì¦?
- Sandbox_Inventory.unity?ì„œ ?ë””??Playë¡??„ë˜ ??ª© ëª¨ë‘ ?•ì¸:
  1. Play ?œì‘ ??InventoryPanel ë¹„í™œ??  2. I ???„ë¥´ë©?? ê?(?œì‹œ/?¨ê?)
  3. ê°€ë°?ê·¸ë¦¬?œê? BagWidthÃ—BagHeight ?¬ê¸°ë¡??Œë”ë§ë¨
  4. InventoryDebugHarness_TEMPë¡??„ì´??ì¶”ê? ??ê·¸ë¦¬??ë°˜ì˜ ?•ì¸
  5. ë³¼ì£¼ë¨¸ë‹ˆ: ë¹„ì–´?ˆì„ ??ë¹??œì‹œ, ?„ì´???¤ì • ???´ë¦„ ?œì‹œ
  6. ?„í† ë¦?UIê°€ Acorns ê°’ì„ ?¬ë°”ë¥´ê²Œ ?œì‹œ
  7. InventoryProvider.Current == PlayerInventory ?¸ìŠ¤?´ìŠ¤ (Play ì¤?
  8. Play Stop ??InventoryProvider.Current == null
  9. ì½˜ì†” ?¤ë¥˜Â·ê²½ê³  ?†ìŒ (Unity ?˜ê²½ ?¸ë? ?´ìŠˆ ?œì™¸)
- CLI ì»´íŒŒ?¼ë§Œ?¼ë¡œ ?™ì‘ ê²€ì¦?ë³´ê³  ê¸ˆì?. ?¤ì œ ?ë””??Play ê²°ê³¼ë¥?ë¡œê·¸/?¤í¬ë¦°ìƒ·?¼ë¡œ ì²¨ë?.

[ì»¤ë°‹ / ë³´ê³ ]
- dev/Inventory ì»¤ë°‹Â·push
- ?„ë£Œ ??result-template.md ?‘ì‹ ë³´ê³ ?œë? Issue #35 ?“ê????¬ë¦¼. ë¯¸ê?ì¦???ª© ëª…ì‹œ.
- ?¸ë??ì„œ ?°ê²°?´ì•¼ ??ì°¸ì¡°(???µí•© ??InventoryProvider ?™ì  êµì²´ ????ë³´ê³ ?œì— ê¸°ë¡.
- PR?€ develop ?€?ìœ¼ë¡??ì„±. Step 1 PR ë¨¼ì? ë³‘í•© ????PR ë³‘í•© ?œì„œ?„ì„ PR ?¤ëª…??ëª…ì‹œ.
```
