using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class TownCardHall
{
    private int dialSelection=1, betRange;
    private bool autoCheckFold, pokerHelp;
    private static readonly Color GlassInk=new(.046f,.057f,.066f,.84f);
    private static readonly Color Mint=new(.52f,.90f,.64f);
    private static readonly string[] Profiles={"신중한 승부사","공격적인 승부사","기회를 보는 승부사"};

    private void HandlePokerInput()
    {
        if(pokerHelp)return;
        if(hand==null || hand.Done)
        {
            if(Keyboard.current?.enterKey.wasPressedThisFrame==true){if(bank==0)bank=120;else Deal();}
            return;
        }
        if(hand.Actor!=0)return;
        if(autoCheckFold){autoCheckFold=false;PlayerAction(fold:hand.ToCall>0);return;}
        var kb=Keyboard.current;
        if(kb==null)return;
        if(kb.leftArrowKey.wasPressedThisFrame)StepAction(-1);
        if(kb.rightArrowKey.wasPressedThisFrame)StepAction(1);
        if(dialSelection==2)
        {
            if(kb.upArrowKey.wasPressedThisFrame)AdjustBet(1);
            if(kb.downArrowKey.wasPressedThisFrame)AdjustBet(-1);
        }
        if(kb.enterKey.wasPressedThisFrame)ConfirmAction();
    }

    private void StepAction(int dir)
    {
        int choices=hand.CanRaise?3:2;
        dialSelection=(dialSelection+dir+choices)%choices;
    }

    private void AdjustBet(int step)
    {
        int increment=1<<betRange;
        raiseSize=Mathf.Clamp(raiseSize+step*increment,hand.Unit,hand.MaxRaise);
    }

    private void ConfirmAction()
    {
        if(hand==null || hand.Done || hand.Actor!=0 || (dialSelection==2 && !hand.CanRaise))return;
        PlayerAction(fold:dialSelection==0,raise:dialSelection==2);
    }

    private void ShadowText(float x,float y,float w,float h,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
    {
        Text(x+1.5f,y+1.5f,w,h,value,size,Color.black,align);
        Text(x,y,w,h,value,size,color,align);
    }

    private bool TabButton(float x,float y,float w,string value,bool lit=false)
    {
        var rect=new Rect(x,y,w,29);
        Panel(rect,GlassInk);Panel(new Rect(x,y+27,w,2),lit?Gold:new Color(.46f,.42f,.34f));
        Text(x,y,w,27,value,14,lit?Gold:Paper,TextAnchor.MiddleCenter);
        return Click(rect);
    }

    private void DrawPoker()
    {
        if(TabButton(20,16,64,"손패",peek))peek=!peek;
        if(TabButton(90,16,64,"조작",pokerHelp))pokerHelp=!pokerHelp;
        if(TabButton(160,16,78,"자리 뜨기")){CloseTable();return;}
        ShadowText(uiWidth-294,15,270,26,"도토리 카드클럽  /  노리밋",17,Paper,TextAnchor.MiddleRight);
        ShadowText(uiWidth-294,41,270,22,"블라인드   1 / 2",14,Gold,TextAnchor.MiddleRight);
        for(int i=0;i<3;i++)
        {
            var at=ScreenPoint(opponents[i].position+Vector3.up*1.18f);
            float x=Mathf.Clamp(at.x-64,12,uiWidth-140),y=Mathf.Clamp(at.y-43,69,uiHeight-260);
            bool active=hand!=null && !hand.Done && hand.Actor==i+1;
            bool folded=hand!=null && hand.Folded[i+1];
            Panel(new Rect(x,y,128,39),new Color(.06f,.06f,.07f,folded?.44f:.76f));
            Panel(new Rect(x,y+37,128,2),active?Mint:Gold*.78f);
            ShadowText(x+5,y,119,19,HoldemHand.Names[i+1]+(hand?.Dealer==i+1?"   Ⓓ":""),15,active?Mint:Paper);
            string details=hand==null?Profiles[i]:hand.Stack[i+1]+"칩   "+(active?"생각 중":hand.Last[i+1]);
            Text(x+5,y+18,120,19,details,12,Paper);
        }

        float left=22,baseY=uiHeight-37;
        ShadowText(left,baseY-24,240,26,"팟   "+(hand?.Pot??0)+"칩",19,Gold);
        ShadowText(left,baseY,255,26,"보유   "+(bank+(hand!=null&&!hand.Done?hand.Stack[0]:0))+"칩",19,Paper);
        if(hand!=null)
        {
            float boardY=baseY-82;
            for(int i=0;i<hand.Board.Count;i++)Card(left+i*38,boardY,hand.Board[i]);
            float holeY=baseY-156;
            for(int i=0;i<2;i++)
            {
                var old=GUI.matrix;
                GUIUtility.RotateAroundPivot(i==0?-10:6,new Vector2(left+27+i*37,holeY+54));
                Card(left+6+i*39,holeY,hand.Hole[0][i]);
                GUI.matrix=old;
            }
            ShadowText(left+100,holeY+6,150,40,playerRank,15,Gold);
        }
        if(hand==null || hand.Done)
        {
            if(hand?.Done==true)DrawShowdown();
            if(TabButton(uiWidth-220,uiHeight-60,194,bank==0?"놀이칩 120개 받기":hand==null?"카드 받기":"다음 핸드",true))
            {if(bank==0)bank=120;else Deal();}
        }
        else if(hand.Actor==0)DrawBetDial();
        else
        {
            ShadowText(uiWidth-267,uiHeight-102,242,30,HoldemHand.Names[hand.Actor]+" 차례",20,Gold,TextAnchor.MiddleRight);
            if(!hand.Folded[0] && hand.Stack[0]>0 && TabButton(uiWidth-223,uiHeight-62,198,autoCheckFold?"예약 취소":"체크 / 폴드 예약",autoCheckFold))
                autoCheckFold=!autoCheckFold;
        }
        if(pokerHelp)
        {
            Panel(new Rect(20,54,422,90),GlassInk);
            Text(31,57,400,27,"원형 메뉴에서 행동 선택 → 중앙에서 확정",16,Gold);
            Text(31,84,400,24,"← → 선택  ·  Enter 확정  ·  ↑ ↓ 레이즈 조절",14,Paper);
            Text(31,109,400,25,"베팅 단위는 절반·두 배로 바꿀 수 있습니다.",14,Paper);
        }
    }

    private void DrawBetDial()
    {
        float cx=uiWidth-130,cy=uiHeight-128;
        var full=new Rect(cx-103,cy-103,206,206);
        if(dialFaces!=null && dialFaces.Length==3)GUI.DrawTexture(full,dialFaces[dialSelection]);
        string[] actions={"폴드",hand.ToCall==0?"체크":"콜 "+hand.ToCall,hand.CanRaise?"레이즈":"잠김"};
        var anchors=new[]{new Vector2(0,-72),new Vector2(63,34),new Vector2(-63,34)};
        for(int i=0;i<3;i++)
            ShadowText(cx+anchors[i].x-38,cy+anchors[i].y-14,76,28,actions[i],16,
                i==dialSelection?Gold:i==2&&!hand.CanRaise?Color.gray:Paper,TextAnchor.MiddleCenter);
        Text(cx-42,cy-21,84,20,"확정",16,Paper,TextAnchor.MiddleCenter);
        Text(cx-42,cy-1,84,21,dialSelection==2?"+"+raiseSize:"ENTER",13,Gold,TextAnchor.MiddleCenter);
        bool pressed=Pressed(out var mouse);
        var d=mouse-new Vector2(cx,cy);
        if(pressed && d.sqrMagnitude<103*103)
        {
            pointerFrame=-1;
            if(d.sqrMagnitude<45*45){ConfirmAction();return;}
            float angle=Mathf.Repeat(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg+150,360);
            int pick=(int)(angle/120);
            if(pick!=2 || hand.CanRaise)dialSelection=pick;
        }
        if(dialSelection!=2 || !hand.CanRaise)return;
        float x=cx-260,y=cy-75;
        Panel(new Rect(x,y,144,154),GlassInk);
        Text(x+7,y+3,130,24,"레이즈  +"+raiseSize,17,Gold,TextAnchor.MiddleCenter);
        if(TabButton(x+6,y+32,42,"−"))AdjustBet(-1);
        if(TabButton(x+96,y+32,42,"+"))AdjustBet(1);
        Text(x+49,y+32,46,28,(1<<betRange).ToString(),15,Paper,TextAnchor.MiddleCenter);
        if(TabButton(x+6,y+70,61,"단위 ½"))betRange=Mathf.Max(0,betRange-1);
        if(TabButton(x+75,y+70,63,"단위 ×2"))betRange=Mathf.Min(15,betRange+1);
        if(TabButton(x+6,y+111,61,"½ 팟"))raiseSize=Mathf.Clamp(hand.Pot/2,hand.Unit,hand.MaxRaise);
        if(TabButton(x+75,y+111,63,"올인"))raiseSize=hand.MaxRaise;
    }

    private void DrawShowdown()
    {
        float x=uiWidth*.5f,y=uiHeight*.52f;
        Panel(new Rect(x-218,y-38,436,hand.Showdown?155:86),GlassInk);
        string title=hand.Showdown?HoldemHand.Ranks[hand.WinningRank/HoldemHand.CategoryDivisor]:"폴드 승리";
        ShadowText(x-212,y-34,424,41,title,30,Paper,TextAnchor.MiddleCenter);
        if(hand.Showdown)
            for(int i=0;i<5;i++)Card(x-112+i*45,y+13,hand.WinningFive[i]);
        ShadowText(x-212,y+(hand.Showdown?72:4),424,37,hand.Result,22,Gold,TextAnchor.MiddleCenter);
    }
}
