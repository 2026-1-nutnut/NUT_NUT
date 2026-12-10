using UnityEngine;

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
        float x=(id%8*128+3)/1024f,y=1-(id/8*144+3)/1024f;
        float w=122/1024f,h=138/1024f;
        var mesh=new Mesh{name="Card print "+id};
        mesh.vertices=new[]{new Vector3(-.132f,0,-.18f),new Vector3(-.132f,0,.18f),new Vector3(.132f,0,.18f),new Vector3(.132f,0,-.18f)};
        mesh.uv=new[]{new Vector2(x,y-h),new Vector2(x,y),new Vector2(x+w,y),new Vector2(x+w,y-h)};
        mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();
        return prints[id]=mesh;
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
            Vector3 offset=community?new Vector3((i-10)*.296f,.018f,0):Seats[seat]+new Vector3(i%2==0?-.142f:.142f,.018f,0);
            from[i]=turning?piece.localPosition:new Vector3(-.83f,.035f,.64f);
            to[i]=offset;dealt[i]=Time.unscaledTime+(fresh?(i%2)*.16f+seat*.055f:community?(i-8)%3*.09f:0);
            shown[i]=id;piece.GetComponent<MeshFilter>().sharedMesh=Print(id);
            piece.localPosition=from[i];
            piece.gameObject.SetActive(true);
        }
        for(int i=0;i<chips.Length;i++)chips[i].gameObject.SetActive(i<Mathf.CeilToInt(Mathf.Sqrt(hand.Pot)));
        button.localPosition=Seats[hand.Dealer]*.71f+new Vector3(.30f,.02f,.07f);
    }

    internal void MoveChips(int seat,bool award)
    {
        wagerFrom=award?chips[0].localPosition:Seats[seat];
        wagerTo=award?Seats[seat]:chips[0].localPosition;
        wagerAt=Time.unscaledTime;
    }

    internal void Tick()
    {
        for(int i=0;i<cards.Length;i++)
        {
            if(!cards[i].gameObject.activeSelf)continue;
            float t=Mathf.Clamp01((Time.unscaledTime-dealt[i])/.29f);
            cards[i].localPosition=Vector3.Lerp(from[i],to[i],Mathf.SmoothStep(0,1,t))+Vector3.up*(.08f*Mathf.Sin(t*Mathf.PI));
            cards[i].localRotation=Quaternion.Euler(0,i>=8?0:i%2==0?-7:7,38*(1-t));
        }
        float progress=Mathf.Clamp01((Time.unscaledTime-wagerAt)/.42f);
        wager.gameObject.SetActive(progress<1);
        wager.localPosition=Vector3.Lerp(wagerFrom,wagerTo,progress)+Vector3.up*.05f;
    }

    internal void Hide()=>root.gameObject.SetActive(false);
    internal void Dispose(){foreach(var mesh in prints)if(mesh)Object.Destroy(mesh);Object.Destroy(root.gameObject);}
}
