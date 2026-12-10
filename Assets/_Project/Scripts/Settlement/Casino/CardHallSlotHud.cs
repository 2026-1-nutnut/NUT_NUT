using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class TownCardHall
{
    private void HandleSlotKeys()
    {
        var kb=Keyboard.current;
        if(kb==null)return;
        if(kb.tabKey.wasPressedThisFrame)paytable=!paytable;
        if(paytable || slot.Failed)return;
        if(slot.BetweenRounds)
        {
            if(kb.nKey.wasPressedThisFrame){slot.Advance();UpdateMeter();}
        }
        else if(slot.Spins==0)
        {
            if(kb.digit1Key.wasPressedThisFrame)BeginRound(true);
            else if(kb.digit2Key.wasPressedThisFrame)BeginRound(false);
        }
        else if(kb.spaceKey.wasPressedThisFrame)PullLever();
    }

    private void DrawSlots()
    {
        float bottom=uiHeight-26;
        Panel(new Rect(18,16,175,80),GlassInk);
        Text(28,19,152,24,"도토리 금고",18,Gold);
        Text(28,44,152,22,$"기한 {slot.Deadline}   /   라운드 {slot.Round}·3",14,Paper);
        Text(28,66,152,21,"누적 당첨   "+slot.Progress+" / "+slot.Goal,15,Gold);
        Panel(new Rect(uiWidth-191,16,171,51),GlassInk);
        Text(uiWidth-181,17,148,25,"도토리   "+(spinning?slotWalletAtSpin:Balance),17,Gold);
        Text(uiWidth-181,41,148,22,"1회 베팅   "+slotStake,14,Paper);
        if(TabButton(uiWidth-190,74,78,"패턴표",paytable))paytable=!paytable;
        if(TabButton(uiWidth-105,74,85,"자리 뜨기")){CloseTable();return;}
        if(paytable){DrawPaytable();return;}

        if(slot.Failed)
        {
            Panel(new Rect(uiWidth*.5f-238,bottom-112,476,112),GlassInk);
            Text(uiWidth*.5f-225,bottom-106,450,39,$"기한 만료   ·   누적 {slot.Progress} / 목표 {slot.Goal}",21,Paper,TextAnchor.MiddleCenter);
            if(TabButton(uiWidth*.5f-94,bottom-51,188,"새 금고 열기",true))
            {slot=new AcornSlotRun();drums.Begin(slot.Stops,slot.Stops);drums.Scroll(ForestReelDisplay.Duration);drums.ShowLines(slot,0);UpdateMeter();}
            return;
        }
        if(!spinning && slot.BetweenRounds){DrawSettlementCounter();return;}
        if(!spinning && slot.Spins==0)
        {
            Panel(new Rect(uiWidth*.5f-273,bottom-104,546,104),GlassInk);
            Text(uiWidth*.5f-259,bottom-101,518,29,"이번 라운드의 회전 수 선택",18,Gold,TextAnchor.MiddleCenter);
            Text(uiWidth*.5f-259,bottom-74,518,23,"회전할 때마다 입력한 도토리를 베팅합니다.",13,Paper,TextAnchor.MiddleCenter);
            if(TabButton(uiWidth*.5f-246,bottom-42,235,"[1]  7회 회전",true))BeginRound(true);
            if(TabButton(uiWidth*.5f+10,bottom-42,235,"[2]  3회 회전   /   무료 부적 선택"))BeginRound(false);
            return;
        }
        Panel(new Rect(20,bottom-60,235,61),GlassInk);
        Text(31,bottom-58,210,26,spinning?"릴 회전 중":"남은 회전   "+slot.Spins,18,Gold);
        Text(31,bottom-33,216,28,spinning?"왼쪽부터 멈춥니다":slot.Payout==0?"같은 기호 3개부터 당첨":slot.Lines.Count+" 패턴   ·   +"+slotAward+"도토리",14,Paper);
        if(spinning)return;
        StakeControl(uiWidth*.5f-156,bottom-36,ref slotStake);
        if(TabButton(uiWidth-224,bottom-35,202,"레버 당기기   [Space]",true))PullLever();
        var handle=ScreenPoint(lever.position+Vector3.up*.54f);
        if(Click(new Rect(handle.x-37,handle.y-40,74,107)))PullLever();
        if(slot.Owned[2])
        {
            var impulse=ScreenPoint(reelFace.position+new Vector3(.86f,-.56f,-.26f));
            bool pressed=TabButton(uiWidth-224,bottom-72,202,slot.Armed?"단추 발동":slot.Charged?"빨간 단추 누르기":"단추 소모",slot.Armed);
            pressed|=Click(new Rect(impulse.x-23,impulse.y-21,46,42));
            if(pressed && slot.Charged){slot.Arm();Cue(betSound,.6f);}
        }
    }

    private void BeginRound(bool longRound)
    {
        slot.StartRound(longRound);drums.ShowLines(slot,0);UpdateMeter();Cue(betSound,.6f);
    }

    private void DrawSettlementCounter()
    {
        float x=uiWidth*.5f-346,y=uiHeight-165;
        Panel(new Rect(x,y,692,151),GlassInk);
        Text(x+14,y+3,658,29,$"정산   ·   누적 당첨 {slot.Progress}/{slot.Goal}   ·   지갑 {Balance} 도토리",17,Gold);
        Text(x+14,y+37,480,28,slot.FreeChoice?"이번 정산에서 부적 하나를 무료로 고를 수 있습니다.":"부적 하나당 8 도토리",15,Paper);
        string advance=slot.Round==3?"기한 결산":"다음 라운드";
        if(TabButton(x+515,y+37,161,advance+" [N]",true)){slot.Advance();UpdateMeter();return;}
        for(int i=0;i<3;i++)
        {
            float col=x+14+221*i;
            if(TabButton(col,y+81,214,AcornSlotRun.Charms[i]+(slot.Owned[i]?"   장착":slot.FreeChoice?"   무료":"   8 도토리"),slot.Owned[i]))
            {
                if(!slot.Owned[i] && (slot.FreeChoice || InventoryProvider.Current?.SpendAcorns(AcornSlotRun.CharmPrice)==true))
                {slot.Equip(i);wagerNotice="";}
                else if(!slot.Owned[i])wagerNotice="부적을 살 도토리가 부족합니다.";
            }
            Text(col,y+111,215,28,AcornSlotRun.Effects[i],13,Paper,TextAnchor.MiddleCenter);
        }
    }

    private void DrawPaytable()
    {
        float x=uiWidth*.5f-231,y=uiHeight*.5f-152;
        Panel(new Rect(x,y,462,304),GlassInk);
        Text(x+22,y+9,420,34,"금고 안쪽의 패턴표",23,Gold);
        Text(x+22,y+48,420,25,"가로·세로·대각선으로 같은 기호가 이어지면 지급",15,Paper);
        for(int i=0;i<7;i++)
        {
            int row=i%4,col=i/4;
            Text(x+25+col*207,y+83+row*29,193,25,AcornSlotRun.Symbols[i]+"    "+AcornSlotRun.Values[i],16,Paper);
        }
        Text(x+22,y+209,420,26,"기호값 ×  배율     3개 ×3   /   4개 ×8   /   5개 ×20",14,Gold);
        Text(x+22,y+239,420,23,"표시된 배당에 1회 베팅액을 곱해 지갑에 지급합니다.",14,Paper);
        if(TabButton(x+153,y+268,156,"기기로 돌아가기",true))paytable=false;
    }
}
