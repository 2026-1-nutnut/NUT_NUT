using System;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class TownCardHall
{
    private int slotStake=1;
    private bool editingStake, replaceDigits;
    private string wagerNotice="";
    private static int Balance=>InventoryProvider.Current?.Acorns??0;

    // Three opponents can each match the player's entire stack.
    private static int PokerBuyIn(int balance)=>Math.Min(120,Math.Min(balance,(int.MaxValue-balance)/3));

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
        Label(x,y,64,36,"1회 베팅",16,Ink);
        if(ActionButton(x+72,y,144,editingStake?amount+" |":amount.ToString("N0"),editingStake))
        {editingStake=true;replaceDigits=true;wagerNotice="";}
        if(ActionButton(x+224,y,64,"최대")){amount=AcornSlotRun.MaximumStake(Balance);editingStake=false;wagerNotice="";}
        if(editingStake)
        {
            Surface(x,y-56,264,36,Walnut);
            Label(x+12,y-56,240,36,"금액 입력 후 Enter",15,Cream);
        }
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
