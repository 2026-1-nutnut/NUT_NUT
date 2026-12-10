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
            if(kb.nKey.wasPressedThisFrame)AdvanceSlotRound();
        }
        else if(kb.spaceKey.wasPressedThisFrame)PullLever();
    }

    private void DrawSlots()
    {
        Surface(16,16,248,88,Cream);
        Label(32,20,216,32,slotPoint.Label,21,Ink,TextAnchor.MiddleLeft,true);
        Label(32,52,216,22,$"기한 {slot.Deadline}    ·    {slot.Round} / 3 라운드",15,Leather);
        Label(32,74,216,24,$"누적 당첨    {slot.Progress:N0} / {slot.Goal:N0}",15,Ink);
        Wallet(spinning?slotWalletAtSpin:Balance);
        if(ActionButton(uiWidth-276,16,76,"도움말")){OpenTutorial();return;}
        if(ActionButton(uiWidth-192,16,76,"배당표",paytable))paytable=!paytable;
        if(ActionButton(uiWidth-108,16,92,"자리 뜨기")){CloseTable();return;}
        if(paytable){DrawPaytable();return;}
        if(slot.Failed)
        {
            float x=(uiWidth-416)*.5f,y=uiHeight-160;
            Surface(x,y,416,144,Cream);
            Label(x+20,y+12,376,32,"기한 만료",22,Ink,TextAnchor.MiddleLeft,true);
            Label(x+20,y+50,376,28,$"누적 당첨 {slot.Progress:N0}    /    목표 {slot.Goal:N0}",16,Ink);
            bool available=playDay.SlotRemaining>0;
            if(ActionButton(x+232,y+92,164,available?"새 게임 시작":"오늘 슬롯 종료",true,available))
            {
                slot=new AcornSlotRun();
                playDay.RecordSlot(slot);
                GameSaveSync.Current?.SaveTown();
                drums.Begin(slot.Stops,slot.Stops);
                drums.Scroll(ForestReelDisplay.Duration);
                drums.ShowLines(slot,0);
                UpdateMeter();
            }
            return;
        }
        if(!spinning && slot.BetweenRounds){DrawSettlementCounter();return;}

        float bottom=uiHeight-84;
        Surface(16,bottom,228,68,Walnut);
        Label(32,bottom+4,200,32,$"오늘 남은 회전    {playDay.SlotRemaining} / {AcornSlotRun.SpinsPerRound}",19,Cream,TextAnchor.MiddleLeft,true);
        string result=spinning?"회전 중":slot.Lines.Count>0?$"{slot.Lines.Count}줄 당첨   +{slotAward:N0} 도토리":"같은 기호 3개부터 당첨";
        Label(32,bottom+36,204,24,result,15,Tan);
        if(spinning)return;
        if(playDay.SlotRemaining==0)
        {
            Surface(uiWidth-316,bottom,300,68,Cream);
            Label(uiWidth-304,bottom+14,276,40,"오늘 라운드 종료 · 내일 다시 오세요",16,Ink,TextAnchor.MiddleCenter);
            return;
        }
        float xBet=uiWidth-508;
        Surface(xBet,bottom,492,68,Tan);
        StakeControl(xBet+12,bottom+16,ref slotStake);
        if(ActionButton(xBet+324,bottom+12,156,"레버 당기기",true,true,44))PullLever();
        var handle=ScreenPoint(lever.position+Vector3.up*.54f);
        if(Click(new Rect(handle.x-37,handle.y-40,74,107)))PullLever();
    }

    private void DrawSettlementCounter()
    {
        float x=(uiWidth-416)*.5f,y=(uiHeight-160)*.5f;
        Surface(x,y,416,160,Cream);
        Label(x+24,y+12,368,40,"라운드 정산",24,Ink,TextAnchor.MiddleLeft,true);
        Label(x+24,y+58,368,28,$"누적 당첨 {slot.Progress:N0} / {slot.Goal:N0} 도토리",16,Ink);
        string action=slot.Round==3?"기한 결산":playDay.SlotRemaining==0?"라운드 마치기":"다음 라운드";
        if(ActionButton(x+220,y+102,172,action,true))
            AdvanceSlotRound();
    }

    private void DrawPaytable()
    {
        float x=(uiWidth-464)*.5f,y=(uiHeight-444)*.5f;
        Surface(x,y,464,444,Cream);
        Label(x+24,y+12,416,36,"슬롯 배당표",24,Ink,TextAnchor.MiddleLeft,true);
        Label(x+24,y+52,416,28,"가로·대각선으로 이어진 같은 기호",16,Ink);
        Label(x+24,y+88,148,24,"기호",15,Leather);
        for(int col=0;col<3;col++)Label(x+164+col*92,y+88,80,24,(col+3)+"개",15,Leather,TextAnchor.MiddleRight);
        for(int i=0;i<AcornSlotRun.Symbols.Length;i++)
        {
            float row=y+116+i*28;
            Label(x+24,row,132,28,AcornSlotRun.Symbols[i],16,Ink);
            for(int col=0;col<3;col++)
            {
                int payout=AcornSlotRun.LineMultiplier(i,col+3);
                Label(x+164+col*92,row,80,28,payout+"배",16,Ink,TextAnchor.MiddleRight);
            }
        }
        Label(x+24,y+316,416,24,$"세로로 같은 기호 3개는 {AcornSlotRun.VerticalTriplePrize}배",16,Ink);
        Label(x+24,y+344,416,24,"합산 배당에서 수수료 10% 공제 · 이론 환수율 90%",14,Leather);
        Label(x+24,y+368,416,24,"수수료의 소수점 이하는 그 비율만큼의 확률로 1개를 뗍니다.",14,Leather);
        if(ActionButton(x+296,y+400,144,"돌아가기",true))paytable=false;
    }
}
