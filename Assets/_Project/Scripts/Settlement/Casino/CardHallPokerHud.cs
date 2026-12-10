using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class TownCardHall
{
    private bool autoCheckFold, pokerHelp;
    private static readonly string[] Profiles={"신중한 승부사","공격적인 승부사","기회를 보는 승부사"};

    private void HandlePokerInput()
    {
        if(pokerHelp || Mouse.current?.rightButton.isPressed==true)return;
        var kb=Keyboard.current;
        if(hand==null || hand.Done)
        {
            if(kb?.enterKey.wasPressedThisFrame==true)Deal();
            return;
        }
        if(hand.Actor!=0)return;
        if(autoCheckFold){autoCheckFold=false;PlayerAction(fold:hand.ToCall>0);return;}
        if(kb==null)return;
        if(hand.CanRaise)
        {
            if(kb.upArrowKey.wasPressedThisFrame)AdjustRaise(1);
            if(kb.downArrowKey.wasPressedThisFrame)AdjustRaise(-1);
        }
        if(kb.digit1Key.wasPressedThisFrame)PlayerAction(fold:true);
        else if(kb.digit2Key.wasPressedThisFrame)PlayerAction();
        else if(kb.digit3Key.wasPressedThisFrame)PlayerAction(raise:true);
    }

    private void AdjustRaise(int direction)
    {
        int step=Keyboard.current?.shiftKey.isPressed==true ? 5 : 1;
        raiseSize=Mathf.Clamp(raiseSize+step*direction,hand.Unit,hand.MaxRaise);
    }

    private void DrawPoker()
    {
        if(peek)
        {
            string info=string.IsNullOrEmpty(playerRank) || hand.Folded[0] ? "우클릭을 놓아 돌아가기" : playerRank+"    ·    우클릭을 놓아 돌아가기";
            float x=(uiWidth-304)*.5f;
            Surface(x,uiHeight-44,304,32,Walnut);
            Label(x,uiHeight-44,304,32,info,15,Cream,TextAnchor.MiddleCenter);
            return;
        }
        Surface(16,16,196,60,Cream);
        Label(32,20,168,30,"텍사스 홀덤",21,Ink,TextAnchor.MiddleLeft,true);
        Label(32,48,172,24,"블라인드 1 / 2 · 수수료 10%",14,Leather);
        Wallet(Balance);
        if(ActionButton(uiWidth-192,16,76,"조작",pokerHelp))pokerHelp=!pokerHelp;
        if(ActionButton(uiWidth-108,16,92,"자리 뜨기")){CloseTable();return;}
        DrawSeats();

        float y=uiHeight-80;
        Surface(16,y,268,64,Walnut);
        Label(32,y+4,232,30,$"팟    {hand?.Pot??0:N0} 도토리",20,Cream,TextAnchor.MiddleLeft,true);
        string hint=hand==null ? "Enter   ·   카드 받기" : hand.Done ? $"수수료 {hand.HouseFee:N0} 도토리" : hand.Folded[0] && hand.Board.Count==0 ? "폴드" : "우클릭 길게   ·   카드 살펴보기";
        Label(32,y+34,236,24,hint,14,Tan);

        if(hand==null || hand.Done)
        {
            if(hand?.Done==true)DrawShowdown();
            int balance=Balance;
            bool canDeal=PokerBuyIn(balance)>0;
            string action=hand==null?"카드 받기":"다음 판";
            if(!canDeal)action=balance==0?"도토리 부족":"지갑 한도 도달";
            if(ActionButton(uiWidth-188,uiHeight-60,172,action,true,canDeal,44))Deal();
        }
        else if(hand.Actor==0)DrawBetActions();
        else if(!hand.Folded[0] && hand.Stack[0]>0)
        {
            if(ActionButton(uiWidth-192,uiHeight-56,176,autoCheckFold?"예약 취소":"체크 / 폴드 예약",autoCheckFold))autoCheckFold=!autoCheckFold;
        }
        if(pokerHelp)
        {
            float x=uiWidth-400;
            Surface(x,60,384,160,Cream);
            Label(x+16,68,352,28,"홀덤 조작",20,Ink,TextAnchor.MiddleLeft,true);
            Label(x+16,100,352,24,"1  폴드     2  체크 / 콜     3  레이즈",16,Ink);
            Label(x+16,128,352,24,"↑ ↓  인상액 조절     Shift와 함께 누르면 5씩",15,Ink);
            Label(x+16,156,352,24,"우클릭을 누르고 있으면 카드를 살펴봅니다.",15,Ink);
            Label(x+16,184,352,24,"수수료는 팟의 10%이며 미콜 금액은 전액 반환됩니다.",14,Ink);
        }
    }

    private void DrawSeats()
    {
        for(int i=0;i<opponents.Length;i++)
        {
            int seat=i+1;
            var at=ScreenPoint(opponents[i].position+Vector3.up*1.18f);
            float x=Mathf.Clamp(at.x-76,16,uiWidth-168);
            float y=Mathf.Clamp(at.y-56,84,uiHeight-204);
            bool active=hand!=null && !hand.Done && hand.Actor==seat;
            bool folded=hand!=null && hand.Folded[seat];
            Surface(x,y,152,48,active?Cream:Walnut);
            Color main=active?Ink:Cream;
            Label(x+12,y+2,94,23,HoldemHand.Names[seat],16,main,TextAnchor.MiddleLeft,true);
            if(hand!=null)Label(x+84,y+2,56,23,hand.Stack[seat].ToString("N0"),15,main,TextAnchor.MiddleRight);
            string status=hand==null?Profiles[i]:folded?"폴드":active?"베팅 차례":hand.Last[seat];
            if(hand?.Dealer==seat)status=string.IsNullOrEmpty(status)?"딜러":"딜러 · "+status;
            Label(x+12,y+24,136,21,status,13,active?Leather:Tan);
        }
    }

    private void DrawBetActions()
    {
        float x=uiWidth-436,y=uiHeight-112;
        Surface(x,y,420,96,Tan);
        if(hand.CanRaise)
        {
            Label(x+12,y+4,96,36,"인상액  "+raiseSize,16,Ink);
            if(ActionButton(x+108,y+6,36,"−",false,raiseSize>hand.Unit,32))AdjustRaise(-1);
            if(ActionButton(x+148,y+6,36,"+",false,raiseSize<hand.MaxRaise,32))AdjustRaise(1);
            if(ActionButton(x+196,y+6,84,"팟의 절반",false,true,32))raiseSize=Mathf.Clamp(hand.Pot/2,hand.Unit,hand.MaxRaise);
            if(ActionButton(x+288,y+6,68,"올인",false,true,32))raiseSize=hand.MaxRaise;
        }
        else Label(x+12,y+6,388,32,"이번 차례에는 추가 인상을 할 수 없습니다.",15,Ink);
        if(ActionButton(x+8,y+48,96,"폴드",false,true,40)){PlayerAction(fold:true);return;}
        string call=hand.ToCall==0?"체크":"콜  "+hand.ToCall;
        if(ActionButton(x+112,y+48,128,call,true,true,40)){PlayerAction();return;}
        string raise=hand.CanRaise?"레이즈  +"+raiseSize:"레이즈 불가";
        if(ActionButton(x+248,y+48,164,raise,false,hand.CanRaise,40))PlayerAction(raise:true);
    }

    private void DrawShowdown()
    {
        float w=408,h=hand.Showdown?148:84,x=(uiWidth-w)*.5f,y=(uiHeight-h)*.5f;
        Surface(x,y,w,h,Cream);
        string rank=hand.Showdown?HoldemHand.Ranks[hand.WinningRank/HoldemHand.CategoryDivisor]:"폴드 승리";
        Label(x+16,y+8,w-32,32,rank,22,Ink,TextAnchor.MiddleCenter,true);
        if(hand.Showdown)
            for(int i=0;i<5;i++)PrintedCard(x+86+i*48,y+44,hand.WinningFive[i]);
        Label(x+12,y+h-44,w-24,36,hand.Result,17,Ink,TextAnchor.MiddleCenter);
    }
}
