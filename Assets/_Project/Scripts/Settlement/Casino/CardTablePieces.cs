using System;
using UnityEngine;
using Object=UnityEngine.Object;

// A small pool for a four-seat table. All face artwork shares one atlas.
internal sealed class CardTablePieces
{
    private readonly Transform root;
    private readonly Mesh[] prints = new Mesh[53];
    private readonly Transform[] cards = new Transform[13], chips = new Transform[12];
    private readonly Vector3[] from = new Vector3[13], to = new Vector3[13];
    private readonly float[] dealt = new float[13];
    private readonly int[] shown = new int[13];
    private readonly Transform button, wager;
    private Vector3 wagerFrom, wagerTo;
    private float wagerAt=-5;
    private static readonly Vector3[] Seats={new(0,0,-.76f),new(-1.64f,0,0),new(0,0,.78f),new(1.64f,0,0)};

    private readonly Transform[] owners=new Transform[4], paws=new Transform[8];
    private readonly Transform[] upperArms=new Transform[2], forearms=new Transform[2];
    private readonly Quaternion[] upperRest=new Quaternion[2], forearmRest=new Quaternion[2];
    private Vector3 playerRestPosition;
    private Quaternion playerRestRotation;
    internal Vector3 HeldCenter=>(cards[0].position+cards[1].position)*.5f;
    internal Vector3 HeldNormal=>root.TransformDirection(new Vector3(.055f,.94f,-.337f).normalized);

    // Fit the printed corners in camera space so both rows survive aspect-ratio changes.
    internal void InspectionView(Camera camera, bool held, int boardCount, out Vector3 center, out Vector3 offset)
    {
        Vector3 normal = boardCount == 0 ? HeldNormal : root.TransformDirection(new Vector3(0,.94f,-.34f).normalized);
        Quaternion axes = Quaternion.LookRotation(-normal, root.forward);
        Quaternion inverse = Quaternion.Inverse(axes);
        Vector3 origin = held ? HeldCenter : cards[8].position;
        Bounds bounds = new Bounds(inverse * ((held ? cards[0] : cards[8]).position - origin), Vector3.zero);
        for (int i = 0; i < cards.Length; i++)
        {
            if (!(held && i < 2) && !(i >= 8 && i < 8 + boardCount)) continue;
            Transform card = cards[i];
            for (int corner = 0; corner < 4; corner++)
            {
                float x = (corner & 1) == 0 ? -.132f : .132f;
                float z = (corner & 2) == 0 ? -.18f : .18f;
                bounds.Encapsulate(inverse * (card.TransformPoint(new Vector3(x,0,z)) - origin));
            }
        }
        center = origin + axes * bounds.center;
        float tan = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
        float halfHeight = Mathf.Max(.27f, Mathf.Max(bounds.extents.y / .78f, bounds.extents.x / (.86f * camera.aspect)));
        float distance = bounds.extents.z + Mathf.Max(camera.nearClipPlane + .08f, halfHeight / tan);
        offset = normal * distance;
    }

    internal void SeatPlayer(Transform model,Transform[] opponents)
    {
        owners[0]=model;
        if(model)
        {
            playerRestPosition=model.localPosition;
            playerRestRotation=model.localRotation;
        }
        for(int seat=0;seat<owners.Length;seat++)
        {
            if(seat>0)owners[seat]=opponents[seat-1];
            if(!owners[seat])continue;
            var bones=owners[seat].GetComponentsInChildren<Transform>(true);
            for(int side=0;side<2;side++)
            {
                string abbreviated=side==0?"L_":"R_";
                string full=side==0?"Left_":"Right_";
                paws[seat*2+side]=Array.Find(bones,b=>b.name==abbreviated+"Hand" || b.name==full+"Hand");
                if(seat!=0)continue;
                upperArms[side]=Array.Find(bones,b=>b.name==abbreviated+"Upperarm");
                forearms[side]=Array.Find(bones,b=>b.name==abbreviated+"Forearm");
                if(upperArms[side])upperRest[side]=upperArms[side].localRotation;
                if(forearms[side])forearmRest[side]=forearms[side].localRotation;
            }
        }
        PosePlayer();
    }

    private void PosePlayer()
    {
        var model=owners[0];
        if(!model)return;
        var table=root.parent;
        model.SetPositionAndRotation(table.TransformPoint(new Vector3(0,.70f,-2.11f)),table.rotation);
        for(int side=0;side<2;side++)
        {
            var shoulder=upperArms[side];var elbow=forearms[side];var paw=paws[side];
            if(!shoulder || !elbow || !paw)continue;
            float outward=Vector3.Dot(shoulder.position-model.position,model.right)>=0?1:-1;
            Vector3 upperDirection=model.TransformDirection(new Vector3(outward*.29f,.27f,.92f));
            shoulder.rotation=Quaternion.FromToRotation(elbow.position-shoulder.position,upperDirection)*shoulder.rotation;
            Vector3 lowerDirection=model.TransformDirection(new Vector3(outward*.04f,.83f,.56f));
            elbow.rotation=Quaternion.FromToRotation(paw.position-elbow.position,lowerDirection)*elbow.rotation;
        }
    }

    internal void LeaveTable()
    {
        var model=owners[0];
        if(model)
        {
            model.SetLocalPositionAndRotation(playerRestPosition,playerRestRotation);
            for(int i=0;i<2;i++)
            {
                if(upperArms[i])upperArms[i].localRotation=upperRest[i];
                if(forearms[i])forearms[i].localRotation=forearmRest[i];
            }
            owners[0]=null;
        }
        Hide();
    }

    internal CardTablePieces(Transform table,Material paper,Material gold,Material ruby)
    {
        root=new GameObject("Dealt cards and pot").transform;
        root.SetParent(table,false);
        root.localPosition=Vector3.up*1.04f;
        for(int i=0;i<cards.Length;i++)
        {
            var card=new GameObject("Card",typeof(MeshFilter),typeof(MeshRenderer));
            cards[i]=card.transform;cards[i].SetParent(root,false);
            card.GetComponent<MeshRenderer>().sharedMaterial=paper;
            if(i>=8)cards[i].localScale=Vector3.one*1.24f;
            card.SetActive(false);shown[i]=-1;
        }
        for(int i=0;i<chips.Length;i++)
        {
            chips[i]=Token("Pot chip",i%3==0?gold:ruby,.102f);
            chips[i].localPosition=new Vector3(-.48f+(i/4)*.115f,.016f+(i%4)*.024f,.42f);
        }
        button=Token("Dealer button",gold,.14f);
        wager=Token("Bet in motion",ruby,.115f);
        Hide();
    }

    private Transform Token(string name,Material material,float size)
    {
        var t=GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
        t.name=name;t.SetParent(root,false);t.localScale=new Vector3(size,.014f,size);
        Object.Destroy(t.GetComponent<Collider>());t.GetComponent<Renderer>().sharedMaterial=material;
        return t;
    }

    private Mesh Print(int id)
    {
        if(prints[id]!=null)return prints[id];
        var mesh=new Mesh{name="Card print "+id};
        var bl=new Vector3(-.132f,0,-.18f);var tl=new Vector3(-.132f,0,.18f);
        var tr=new Vector3(.132f,0,.18f);var br=new Vector3(.132f,0,-.18f);
        mesh.vertices=new[]{bl,tl,tr,br,br,tr,tl,bl};
        var uv=new Vector2[8];
        SetUV(uv,0,id);
        SetUV(uv,4,52);
        mesh.uv=uv;
        mesh.triangles=new[]{0,1,2,0,2,3,4,5,6,4,6,7};
        mesh.RecalculateNormals();
        return prints[id]=mesh;
    }

    private static void SetUV(Vector2[] uv,int start,int id)
    {
        float x=(id%8*128+3)/1024f,y=1-(id/8*144+3)/1024f;
        const float w=122/1024f,h=138/1024f;
        uv[start]=new Vector2(x,y-h);uv[start+1]=new Vector2(x,y);
        uv[start+2]=new Vector2(x+w,y);uv[start+3]=new Vector2(x+w,y-h);
    }

    internal void Refresh(HoldemHand hand,bool fresh)
    {
        root.gameObject.SetActive(true);
        for(int i=0;i<cards.Length;i++)
        {
            bool community=i>=8;
            int seat=i/2;
            bool visible=community?i-8<hand.Board.Count:!hand.Folded[seat];
            var piece=cards[i];
            if(!visible){piece.gameObject.SetActive(false);shown[i]=-1;continue;}
            int id=community?hand.Board[i-8]:seat==0||hand.Showdown?hand.Hole[seat][i%2]:52;
            if(!fresh && shown[i]==id)continue;
            bool turning=piece.gameObject.activeSelf && !fresh;
            if(community)to[i]=new Vector3((i-10)*.36f,.018f,-.12f);
            from[i]=turning?piece.localPosition:new Vector3(-.83f,.035f,.64f);
            dealt[i]=Time.unscaledTime+(fresh?(i%2)*.16f+seat*.055f:community?(i-8)%3*.09f:0);
            shown[i]=id;piece.GetComponent<MeshFilter>().sharedMesh=Print(id);
            piece.localPosition=from[i];
            piece.gameObject.SetActive(true);
        }
        for(int i=0;i<chips.Length;i++)chips[i].gameObject.SetActive(i<Mathf.CeilToInt(Mathf.Sqrt(hand.Pot)));
        // Put the marker beside each seat, clear of the ranks along the community row.
        Vector3 besideSeat = hand.Dealer % 2 == 0 ? new Vector3(.42f,.026f,-.09f) : new Vector3(0,.026f,.32f);
        button.localPosition=Seats[hand.Dealer]*.82f+besideSeat;
    }

    internal void MoveChips(int seat,bool award)
    {
        wagerFrom=award?chips[0].localPosition:Seats[seat];
        wagerTo=award?Seats[seat]:chips[0].localPosition;
        wagerAt=Time.unscaledTime;
    }

    private void Grip(int index,bool showdown,out Vector3 center,out Quaternion rotation)
    {
        int seat=index/2;
        var owner=owners[seat];
        var paw=paws[index];
        Vector3 facing=owner?owner.forward:root.forward;
        Vector3 normal=seat==0?HeldNormal:(Vector3.up*.62f+facing*(showdown?.78f:-.78f)).normalized;
        var upright=Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up,normal),normal);
        Vector3 anchor=paw?paw.position:owner?owner.TransformPoint(new Vector3(index%2==0?-.15f:.15f,.48f,.37f)):
            root.TransformPoint(Seats[seat]+Vector3.up*.25f);
        var other=paws[index^1];
        float side=other?Mathf.Sign(Vector3.Dot(anchor-other.position,upright*Vector3.right)):(index%2==0?-1:1);
        rotation=Quaternion.AngleAxis(-side*9,normal)*upright;
        center=anchor+rotation*(Vector3.forward*.145f-Vector3.right*(side*.058f))+normal*.028f;
    }

    internal void Tick(bool showdown)
    {
        PosePlayer();
        for(int i=0;i<cards.Length;i++)
        {
            if(!cards[i].gameObject.activeSelf)continue;
            float t=Mathf.Clamp01((Time.unscaledTime-dealt[i])/.29f);
            var card=cards[i];
            float blend=Mathf.SmoothStep(0,1,t);
            if(i<8)
            {
                Grip(i,showdown,out var center,out var rotation);
                card.SetPositionAndRotation(Vector3.Lerp(root.TransformPoint(from[i]),center,blend),
                    Quaternion.Slerp(root.rotation,rotation,blend));
            }
            else
            {
                card.localPosition=Vector3.Lerp(from[i],to[i],blend)+Vector3.up*(.08f*Mathf.Sin(t*Mathf.PI));
                card.localRotation=Quaternion.Euler(0,0,38*(1-t));
            }
        }
        float progress=Mathf.Clamp01((Time.unscaledTime-wagerAt)/.42f);
        wager.gameObject.SetActive(progress<1);
        wager.localPosition=Vector3.Lerp(wagerFrom,wagerTo,progress)+Vector3.up*.05f;
    }

    internal void Hide()=>root.gameObject.SetActive(false);
    internal void Dispose(){foreach(var mesh in prints)if(mesh)Object.Destroy(mesh);Object.Destroy(root.gameObject);}
}
