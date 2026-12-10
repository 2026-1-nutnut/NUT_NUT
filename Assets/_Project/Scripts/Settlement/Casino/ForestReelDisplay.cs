using UnityEngine;

internal sealed class ForestReelDisplay
{
    private readonly Transform root;
    private readonly Mesh[] meshes=new Mesh[5];
    private readonly MeshRenderer[] reels=new MeshRenderer[5];
    private readonly float[] from=new float[5], end=new float[5];
    private readonly MaterialPropertyBlock stamp=new();
    private readonly LineRenderer line;
    private int lastLine=-1;
    internal const float Pitch=.427f, Height=1.04f;
    internal const float Duration=2.5f;
    private static readonly int Travel=Shader.PropertyToID("_Travel");

    internal ForestReelDisplay(Transform face, Material print, Material brass,AcornSlotRun run)
    {
        root=face;
        for(int col=0;col<5;col++)
        {
            var holder=new GameObject("Printed drum "+(col+1),typeof(MeshFilter),typeof(MeshRenderer));
            holder.transform.SetParent(face,false);holder.transform.localPosition=Vector3.right*((col-2)*Pitch);
            var vertices=new Vector3[22];var uv=new Vector2[22];var triangles=new int[60];
            for(int y=0;y<=10;y++)
            {
                float t=y/10f;float z=.055f*Mathf.Pow(t*2-1,2);
                for(int side=0;side<2;side++)
                {
                    int v=y*2+side;
                    vertices[v]=new Vector3((side-.5f)*(Pitch-.012f),(.5f-t)*Height,z);
                    uv[v]=new Vector2((col+.012f+side*.976f)/5f,t);
                }
                if(y==10)continue;
                int a=y*2, j=y*6;
                triangles[j]=a;triangles[j+1]=a+1;triangles[j+2]=a+2;
                triangles[j+3]=a+1;triangles[j+4]=a+3;triangles[j+5]=a+2;
            }
            var mesh=new Mesh{name="Drum face"};mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=triangles;mesh.RecalculateBounds();
            meshes[col]=mesh;holder.GetComponent<MeshFilter>().sharedMesh=mesh;
            reels[col]=holder.GetComponent<MeshRenderer>();reels[col].sharedMaterial=print;
            reels[col].shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;reels[col].receiveShadows=false;
            SetPhase(col,run.Stops[col]);
        }
        line=new GameObject("Winning line").AddComponent<LineRenderer>();line.transform.SetParent(root,false);
        line.sharedMaterial=brass;line.useWorldSpace=false;line.widthMultiplier=.024f;
        line.numCornerVertices=2;line.numCapVertices=2;line.enabled=false;
    }

    private void SetPhase(int col,float position)
    {
        stamp.SetFloat(Travel,position);reels[col].SetPropertyBlock(stamp);
    }

    internal void Begin(int[] previous,int[] targets)
    {
        line.enabled=false;lastLine=-1;
        for(int i=0;i<5;i++)
        {
            from[i]=previous[i];
            end[i]=previous[i]+16*(1+i%2)+(targets[i]-previous[i]+16)%16;
        }
    }

    internal int Scroll(float elapsed)
    {
        int stopped=0;
        for(int col=0;col<5;col++)
        {
            float t=Mathf.Clamp01(elapsed/(Duration-.88f+col*.22f));
            float ease=t*t*(3-2*t);
            SetPhase(col,Mathf.Lerp(from[col],end[col],ease));
            if(t>=1)stopped++;
        }
        return stopped;
    }

    internal void ShowLines(AcornSlotRun run,float elapsed)
    {
        if(run.Lines.Count==0){line.enabled=false;return;}
        int index=(int)(elapsed/.83f)%run.Lines.Count;
        if(index!=lastLine || !line.enabled)
        {
            int[] cells=run.Lines[index];line.positionCount=cells.Length;
            for(int i=0;i<cells.Length;i++)
                line.SetPosition(i,new Vector3((cells[i]%5-2)*Pitch,(1-cells[i]/5)*Height/3f-.085f,-.03f));
            lastLine=index;
        }
        line.enabled=true;
    }

    internal void Dispose()
    {
        foreach(var m in meshes)if(m)Object.Destroy(m);
    }
}
