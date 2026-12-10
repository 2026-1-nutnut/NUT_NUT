using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class TownCardHall : MonoBehaviour
{
    [SerializeField] private TownInteractable door, exit, poker;
    [SerializeField] private TownInteractable slotPoint;
    [SerializeField] private Renderer idlePrint;
    [SerializeField] private Transform foyer, street, cardTable, reelFace;
    [SerializeField] private Material reelPrint;
    [SerializeField] private Texture2D acornIcon;
    [SerializeField] private Transform[] opponents;
    private GamePanelStyle panelSkin;

    [SerializeField] private Material cardPrint, brassChip, redChip;
    [SerializeField] private Transform lever;
    [SerializeField] private TextMesh readout;
    [SerializeField] private AudioClip dealSound, betSound, tickSound, winSound;
    [SerializeField] private AudioClip interiorMusic;
    private AudioSource sound;
    private AudioSource music;
    private CardTablePieces pieces;
    private AcornSlotRun slot=new();
    private CasinoPlayDay playDay;
    private ForestReelDisplay drums;
    private bool spinning, paytable;
    private float spinAt, landedAt;
    private int stoppedReels,slotWalletAtSpin,slotAward;
    private IInventory pokerWallet;
    private readonly Quaternion[] seatPose=new Quaternion[3];
    private readonly float[] gestureTime={-5,-5,-5};
    private int raiseSize=2;
    private int[] lastStacks;
    private bool peek;
    private int winnerSeat;
    private Renderer[] hiddenAtSlot=Array.Empty<Renderer>();
    private int pointerFrame=-1;
    private int lastPokerActionFrame=-1;
    private Vector2 pressedScreen;

    private bool Pressed(out Vector2 point)
    {
        point=new Vector2(pressedScreen.x/uiScale,(Screen.height-pressedScreen.y)/uiScale);
        return pointerFrame==Time.frameCount && Event.current.type==EventType.Repaint;
    }

    private bool Click(Rect area)
    {
        if(!Pressed(out var mouse) || !area.Contains(mouse))return false;
        pointerFrame=-1;
        return true;
    }
    private float seatTime;
    private Canvas[] hiddenHud=Array.Empty<Canvas>();

    private void Awake()
    {
        panelSkin=GamePanelStyle.Current;
        sound=gameObject.AddComponent<AudioSource>();sound.playOnAwake=false;
        if(cardPrint!=null)pieces=new CardTablePieces(cardTable,cardPrint,brassChip,redChip);
        for(int i=0;i<opponents.Length;i++)seatPose[i]=opponents[i].localRotation;
        if(idlePrint)idlePrint.enabled=false;
        drums=new ForestReelDisplay(reelFace,reelPrint,brassChip,slot);
        UpdateMeter();
    }

    private void OnDestroy(){pieces?.Dispose();drums?.Dispose();}
    private void Cue(AudioClip clip,float volume){if(clip!=null)sound.PlayOneShot(clip,volume);}
    private void UpdateMeter()
    {
        if(!readout)return;
        readout.text=spinning?"•   •   •":slot.Failed?"기한 만료":slot.Lines.Count>0?"+"+slotAward+"   /   "+slot.Lines.Count+" 패턴":
            "목표  "+slot.Progress+" / "+slot.Goal;
    }

    private enum Table { None, Poker, Slots }
    private Table table;
    private readonly System.Random random = new();
    private TownPlayerTemp player;
    private HoldemHand hand;
    private int button=3;
    private float nextAction;
    private bool inside;
    private Camera tableCamera;
    private Vector3 previousCameraPosition;
    private Quaternion previousCameraRotation;
    private string playerRank;

    private void OnEnable()
    {
        if(door==null)return;
        door.OnInteracted+=Interact; exit.OnInteracted+=Interact;
        poker.OnInteracted+=Interact; slotPoint.OnInteracted+=Interact;
        if(inside)StartInteriorMusic();
    }

    private void OnDisable()
    {
        if(door!=null)
        {
            door.OnInteracted-=Interact; exit.OnInteracted-=Interact;
            poker.OnInteracted-=Interact; slotPoint.OnInteracted-=Interact;
        }
        if(inside)StopInteriorMusic();
        CloseTable();
    }

    private void StartInteriorMusic()
    {
        if(!interiorMusic)return;
        if(!music)
        {
            music=gameObject.AddComponent<AudioSource>();
            music.playOnAwake=false;
            music.loop=true;
            music.spatialBlend=0f;
            music.clip=interiorMusic;
            SettingsAudioGain.Bind(music,SettingsAudioChannel.Bgm);
        }
        SoundManager.Instance?.PauseBgm();
        if(!music.isPlaying)music.Play();
    }

    private void StopInteriorMusic()
    {
        if(!music)return;
        music.Stop();
        SoundManager.Instance?.ResumeBgm();
    }

    private void Interact(TownInteractable point)
    {
        if(table!=Table.None || TownInputLock.IsLocked || SettingsController.IsOpen)return;
        if(player==null)player=FindFirstObjectByType<TownPlayerTemp>();
        if(player==null)return;
        if(point==door || point==exit)
        {
            inside=point==door;
            var target=inside?foyer:street;
            var controller=player.GetComponent<CharacterController>();
            float pivotHeight=player.transform.position.y-controller.bounds.min.y;
            player.Teleport(target.position+Vector3.up*pivotHeight,target.rotation);
            if(inside)StartInteriorMusic(); else StopInteriorMusic();
            Camera.main?.GetComponent<TownThirdPersonCameraLink_TEMP>()?.SnapBehindTarget();
            return;
        }
        if(!inside)return;
        SyncPlayDay();
        table=point==poker?Table.Poker:Table.Slots;
        editingStake=false;wagerNotice="";
        tableCamera=Camera.main;
        if(tableCamera!=null)
        {
            previousCameraPosition=tableCamera.transform.position;
            previousCameraRotation=tableCamera.transform.rotation;
        }
        hiddenHud=FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c=>c.enabled &&
            (c.name=="Quick Bar" || c.name=="TownTutorialCanvas" || c.name=="TutorialLandlordMark" || c.name=="QuestCanvas_TEMP")).ToArray();
        foreach(var hud in hiddenHud)hud.enabled=false;
        if(table==Table.Poker)
            pieces?.SeatPlayer(player.transform.Find("Model"),opponents);
        else
        {
            hiddenAtSlot=player.GetComponentsInChildren<Renderer>(true)
                .Where(r=>r && !r.forceRenderingOff).ToArray();
            foreach(var renderer in hiddenAtSlot)renderer.forceRenderingOff=true;
        }
        pointerFrame=-1;
        peek=false;seatTime=Time.unscaledTime;
        if(!PlayerPrefs.HasKey(TutorialSeenKey))OpenTutorial();
        TownInputLock.Lock();
        Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
    }

    private void CloseTable()
    {
        if(table==Table.None)return;
        lessonIndex=-1;
        if(hand!=null && !hand.Done)
        {
            // Finish the hand under normal table rules, including side pots for an all-in player.
            while(!hand.Done)
                if(hand.Actor==0)hand.Act(fold:true); else hand.PlayBot();
            Credit(pokerWallet,hand.Awards[0]);
            GameSaveSync.Current?.SaveTown();
        }
        if(spinning)StopDrums();
        paytable=false;
        foreach(var renderer in hiddenAtSlot)if(renderer)renderer.forceRenderingOff=false;
        hiddenAtSlot=Array.Empty<Renderer>();
        pieces?.LeaveTable();
        for(int i=0;i<opponents.Length;i++)opponents[i].localRotation=seatPose[i];
        foreach(var hud in hiddenHud)if(hud!=null)hud.enabled=true;
        hiddenHud=Array.Empty<Canvas>();
        if(hand!=null)lastStacks=hand.Stack;
        hand=null;
        table=Table.None;
        if(tableCamera!=null)tableCamera.transform.SetPositionAndRotation(previousCameraPosition,previousCameraRotation);
        tableCamera=null;
        TownInputLock.Unlock();
    }

    private void LateUpdate()
    {
        // SceneMusic can start a new village track when the day phase changes indoors.
        if(inside && music)SoundManager.Instance?.PauseBgm();
        if(tableCamera==null || table==Table.None)return;
        bool cards=table==Table.Poker;
        if(cards)
        {
            for(int i=0;i<opponents.Length;i++)
            {
                float since=Time.unscaledTime-gestureTime[i];
                float beat=since<.88f?Mathf.Sin(since/.88f*Mathf.PI):0;
                float idle=Mathf.Sin((Time.unscaledTime-seatTime)*(1.4f+.27f*i)+i)*1.7f;
                opponents[i].localRotation=seatPose[i]*Quaternion.Euler(idle+beat*(i==1?-10:7),beat*(i-1)*10,0);
            }
            pieces?.Tick(hand!=null && hand.Showdown);
        }
        peek=cards && !TutorialOpen && hand!=null && (!hand.Folded[0] || hand.Board.Count>0) && pieces!=null &&
             Mouse.current?.rightButton.isPressed==true;
        Vector3 center, offset;
        if(peek)
        {
            pieces.InspectionView(tableCamera,!hand.Folded[0],hand.Board.Count,out center,out offset);
        }
        else if(cards)
        {
            center=cardTable.TransformPoint(new Vector3(0,1.13f,-.16f));
            offset=cardTable.TransformVector(new Vector3(.86f,1.68f,-3.86f));
            if(hand!=null && !hand.Done && hand.Actor>0)
                center=Vector3.Lerp(center,opponents[hand.Actor-1].position+Vector3.up*.55f,.08f);
            if(hand!=null && hand.Done && winnerSeat>0)
            {
                center=Vector3.Lerp(center,opponents[winnerSeat-1].position+Vector3.up*.62f,.47f);
                offset*=.80f;
            }
        }
        else
        {
            center=reelFace.position+new Vector3(.12f,0,0);
            offset=new Vector3(.04f,.32f,-2.77f);
        }
        float blend=1-Mathf.Exp(-Time.unscaledDeltaTime*(peek?14:9));
        var rig=tableCamera.transform;
        rig.SetPositionAndRotation(Vector3.Lerp(rig.position,center+offset,blend),
            Quaternion.Slerp(rig.rotation,Quaternion.LookRotation(-offset,peek?cardTable.forward:Vector3.up),blend));
    }

    private void Update()
    {
        if(table==Table.None)return;
        SyncPlayDay();
        var mouse=Mouse.current;
        if(mouse!=null && mouse.leftButton.wasPressedThisFrame)
        {pressedScreen=mouse.position.ReadValue();pointerFrame=Time.frameCount;}
        if(TutorialOpen){HandleTutorialKeys();return;}
        if(tutorialDismissedFrame==Time.frameCount)return;
        if(table==Table.Slots && ReadStake(ref slotStake))return;
        if(Keyboard.current?.escapeKey.wasPressedThisFrame==true){CloseTable();return;}
        if(table==Table.Poker && hand!=null && !hand.Done && hand.Actor!=0 && Time.unscaledTime>=nextAction)
        {
            int actor=hand.Actor;int before=hand.Pot;hand.PlayBot(); AfterAction(actor,before);
        }
        if(table==Table.Poker){HandlePokerInput();return;}
        if(spinning)
        {
            float elapsed=Time.unscaledTime-spinAt;
            int stopped=drums.Scroll(elapsed);
            lever.localRotation=Quaternion.Euler(-48*Mathf.Sin(Mathf.Min(elapsed/.53f,1)*Mathf.PI),0,0);
            if(stopped>stoppedReels){Cue(tickSound,.8f);stoppedReels=stopped;}
            if(elapsed>=ForestReelDisplay.Duration)StopDrums();
        }
        else
        {
            drums.ShowLines(slot,Time.unscaledTime-landedAt);
            HandleSlotKeys();
        }
    }

    private void Deal()
    {
        if(hand!=null && !hand.Done)return;
        SyncPlayDay();
        if(playDay.PokerRemaining==0){wagerNotice="오늘의 홀덤 3판을 모두 플레이했습니다.";return;}
        var wallet=InventoryProvider.Current;
        int buyIn=PokerBuyIn(wallet?.Acorns??0);
        if(buyIn<1)return;
        int nextButton=(button+1)%4;
        var nextHand=new HoldemHand(buyIn,nextButton,random,hand?.Stack??lastStacks);
        if(!wallet.SpendAcorns(nextHand.Paid[0]))return;
        pokerWallet=wallet;
        hand=nextHand;
        button=nextButton;
        playDay.pokerHands++;
        GameSaveSync.Current?.SaveTown();
        wagerNotice="";
        raiseSize=hand.Done?0:hand.Unit;autoCheckFold=false;
        playerRank="";
        pieces?.Refresh(hand,true);Cue(dealSound,.85f);
        nextAction=Time.unscaledTime+1.1f;
    }

    private void AfterAction(int actor,int previousPot)
    {
        if(hand.Board.Count>=3)
            playerRank=HoldemHand.Ranks[HoldemHand.Rank(hand.Board.Concat(hand.Hole[0]))/HoldemHand.CategoryDivisor];
        if(actor>0)gestureTime[actor-1]=Time.unscaledTime;
        pieces?.Refresh(hand,false);
        if(hand.Pot>previousPot){pieces?.MoveChips(actor,false);Cue(betSound,.70f);}
        else Cue(dealSound,.40f);
        if(hand.Done)
        {
            Credit(pokerWallet,hand.Awards[0]);
            GameSaveSync.Current?.SaveTown();
            winnerSeat=Array.IndexOf(hand.Awards,hand.Awards.Max());
            pieces?.MoveChips(winnerSeat,true);Cue(winSound,.5f);
        }
        else {raiseSize=hand.Unit;}
        nextAction=Time.unscaledTime+.90f+((actor+4)%3)*.16f;
    }

    private void PlayerAction(bool fold=false,bool raise=false)
    {
        if(lastPokerActionFrame==Time.frameCount || hand==null || hand.Done || hand.Actor!=0 || (raise && !hand.CanRaise))return;
        int cost=fold?0:hand.ToCall;
        if(raise && hand.CanRaise)cost+=Math.Clamp(raiseSize,hand.Unit,hand.MaxRaise);
        if(cost>0 && !pokerWallet.SpendAcorns(cost)){wagerNotice="베팅할 도토리가 부족합니다.";return;}
        wagerNotice="";
        lastPokerActionFrame=Time.frameCount;
        int pot=hand.Pot;hand.Act(fold,raise,raiseSize);AfterAction(0,pot);
        if(cost>0 && !hand.Done)GameSaveSync.Current?.SaveTown();
    }

    private void PullLever()
    {
        SyncPlayDay();
        if(spinning || slot.Spins==0 || slot.Failed)return;
        if(playDay.SlotRemaining==0){wagerNotice="오늘의 슬롯머신 라운드를 마쳤습니다.";return;}
        var wallet=InventoryProvider.Current;
        int balance=wallet?.Acorns??0;
        int maximumStake=AcornSlotRun.MaximumStake(balance);
        if(slotStake>CasinoPlayDay.MaxBet)
        {wagerNotice=$"1회 최대 베팅은 {CasinoPlayDay.MaxBet} 도토리입니다.";return;}
        if(slotStake>maximumStake && slotStake<=balance)
        {wagerNotice=$"지갑 한도에 따른 최대 베팅은 {maximumStake:N0} 도토리입니다.";return;}
        if(slotStake<1 || wallet==null || !wallet.SpendAcorns(slotStake))
        {wagerNotice="보유 도토리 안에서 1 이상을 입력하세요.";return;}
        editingStake=false;wagerNotice="";
        var old=(int[])slot.Stops.Clone();
        slotWalletAtSpin=wallet.Acorns;
        slot.Draw(random,slotStake);
        slotAward=Credit(wallet,slot.Payout);
        playDay.slotSpins++;
        playDay.RecordSlot(slot);
        GameSaveSync.Current?.SaveTown();
        drums.Begin(old,slot.Stops);
        spinAt=Time.unscaledTime;spinning=true;stoppedReels=0;
        Cue(betSound,.7f);UpdateMeter();
    }

    private void AdvanceSlotRound()
    {
        slot.Advance();
        playDay.RecordSlot(slot);
        GameSaveSync.Current?.SaveTown();
        wagerNotice="";
        UpdateMeter();
    }

    private void StopDrums()
    {
        drums.Scroll(ForestReelDisplay.Duration);spinning=false;landedAt=Time.unscaledTime;
        lever.localRotation=Quaternion.identity;drums.ShowLines(slot,0);
        if(slot.Payout>0)Cue(winSound,.65f);
        UpdateMeter();
    }

    private float uiScale, uiWidth, uiHeight;

    private Vector2 ScreenPoint(Vector3 position)
    {
        var pt=tableCamera.WorldToScreenPoint(position);
        return new Vector2(pt.x/uiScale,(Screen.height-pt.y)/uiScale);
    }

    private void OnGUI()
    {
        if(table==Table.None || tableCamera==null)return;
        var old=GUI.matrix;
        uiScale=Mathf.Min(Screen.width/1080f,Screen.height/625f);
        uiWidth=Screen.width/uiScale;uiHeight=Screen.height/uiScale;
        GUI.matrix=Matrix4x4.Scale(new Vector3(uiScale,uiScale,1));
        try
        {
            if(TutorialOpen){DrawTutorial();return;}
            if(tutorialDismissedFrame==Time.frameCount)return;
            if(table==Table.Poker)DrawPoker();
            else DrawSlots();
            if(wagerNotice!="")
            {
                float x=(uiWidth-384)*.5f;
                Surface(x,uiHeight-158,384,36,GamePanelStyle.Walnut);
                Label(x,uiHeight-158,384,36,wagerNotice,15,GamePanelStyle.Cream,TextAnchor.MiddleCenter);
            }
        }
        finally{GUI.matrix=old;}
    }

}
