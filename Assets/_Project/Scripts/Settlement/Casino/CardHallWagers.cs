using System;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class TownCardHall
{
    private int slotStake=1;
    private bool editingStake, replaceDigits;
    private string wagerNotice="";
    private static int Balance=>InventoryProvider.Current?.Acorns??0;

    // Inventory currency is an int with saturating addition. Keep payout math in long.
    private static int Credit(IInventory owner,long amount)
    {
        if(owner==null || amount<=0)return 0;
        int award=(int)Math.Min(int.MaxValue-(long)owner.Acorns,amount);
        owner.AddAcorns(award);
        return award;
    }

    private void StakeControl(float x,float y,ref int amount)
    {
        Text(x,y,90,25,"베팅 도토리",14,Gold);
        if(TabButton(x+91,y,135,editingStake?amount+" ▏":amount+"  ✎",editingStake))
        {editingStake=true;replaceDigits=true;wagerNotice="";}
        if(TabButton(x+232,y,60,"최대")){amount=Balance;editingStake=false;wagerNotice="";}
        if(editingStake)Text(x,y-23,292,21,"금액을 입력하고 Enter로 확정",13,Paper,TextAnchor.MiddleRight);
    }

    private bool ReadStake(ref int value)
    {
        if(!editingStake)return false;
        var k=Keyboard.current;
        if(k==null)return true;
        if(k.escapeKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)
        {editingStake=false;return true;}
        if((k.ctrlKey.isPressed||k.leftCommandKey.isPressed) && k.aKey.wasPressedThisFrame)replaceDigits=true;
        if((k.ctrlKey.isPressed||k.leftCommandKey.isPressed) && k.vKey.wasPressedThisFrame &&
            int.TryParse(GUIUtility.systemCopyBuffer,out int pasted) && pasted>=0){value=pasted;replaceDigits=true;}
        if(k.backspaceKey.wasPressedThisFrame || k.deleteKey.wasPressedThisFrame){value=replaceDigits?0:value/10;replaceDigits=false;}
        for(int n=0;n<=9;n++)
        {
            Key digit=n==0?Key.Digit0:(Key)((int)Key.Digit1+n-1);
            Key pad=(Key)((int)Key.Numpad0+n);
            if(k[digit].wasPressedThisFrame||k[pad].wasPressedThisFrame)
            {value=(int)Math.Min(int.MaxValue,(replaceDigits?0L:value)*10+n);replaceDigits=false;}
        }
        return true;
    }
}
