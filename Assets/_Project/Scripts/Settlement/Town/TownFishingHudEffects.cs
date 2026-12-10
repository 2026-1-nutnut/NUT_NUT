using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Transient, geometry-based accents on the fishing meter. They use the existing
// panel palette and leave the actual fill and tension indicator readable.
internal sealed class TownFishingHudEffects : MaskableGraphic
{
    private const float Left = -92f;
    private const float Width = 280f;
    private static readonly Color Gold = new Color32(246, 202, 107, 255);
    private static readonly Color Ivory = new Color32(255, 244, 205, 255);
    private static readonly Color Ember = new Color32(246, 126, 77, 255);
    private static readonly Color Red = new Color32(203, 74, 53, 255);
    private readonly System.Random random = new System.Random();
    private readonly List<Spark> sparks = new(96);

    private struct Spark
    {
        internal Vector2 origin, velocity;
        internal Color tint;
        internal float age, life, size, rotation;
    }

    private float progress, tension, time, gainAmount, rushAmount;
    private float nextGain, nextRush, resultAge;
    private float reelY = -90f, tensionY = -112f;
    private bool hasMeter, wasRushing, result, landed, hasIcon;

    internal void ResetEffects()
    {
        sparks.Clear();
        progress = tension = time = gainAmount = rushAmount = nextGain = nextRush = resultAge = 0f;
        reelY = -90f;
        tensionY = -112f;
        hasMeter = wasRushing = result = landed = hasIcon = false;
        SetVerticesDirty();
    }

    internal void Fight(float dt, float value, float strain, float delta, bool rushing)
    {
        hasMeter = true;
        progress = value;
        tension = strain;
        bool gaining = delta > .0001f;
        gainAmount = Mathf.MoveTowards(gainAmount, gaining ? 1f : 0f, dt * 5f);
        rushAmount = Mathf.MoveTowards(rushAmount, rushing ? 1f : 0f, dt * 7f);
        nextGain -= dt;
        nextRush -= dt;

        Vector2 head = new Vector2(Left + Width * progress, reelY);
        if (gaining && nextGain <= 0f)
        {
            Emit(head, Gold, 4, 64f, -1f);
            nextGain = .075f;
        }
        if (rushing && (!wasRushing || nextRush <= 0f))
        {
            Vector2 needle = new Vector2(Left + Width * tension, tensionY);
            Emit(needle, Ember, wasRushing ? 2 : 9, 68f, 0f);
            nextRush = .15f;
        }
        if (delta < -.0001f && rushing && nextGain <= 0f)
        {
            Emit(head, Red, 2, 45f, 1f);
            nextGain = .12f;
        }
        wasRushing = rushing;
        Tick(dt);
    }

    internal void BeginResult(bool success, bool icon)
    {
        result = true;
        landed = success;
        hasIcon = icon;
        gainAmount = rushAmount = 0f;
        resultAge = 0f;
        sparks.Clear();
        if (hasIcon)
        {
            reelY = -126f;
            tensionY = -148f;
        }
        var color = success ? Gold : Ember;
        Vector2 head = new Vector2(Left + Width * progress, reelY);
        Emit(head, color, success ? 28 : 16, success ? 125f : 86f, success ? -1f : 0f);
        if (hasIcon) Emit(new Vector2(-160f,-48f), Gold, 26, 108f, 0f);
        SetVerticesDirty();
    }

    internal void Tick(float dt)
    {
        time += dt;
        if (result) resultAge += dt;
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            var spark = sparks[i];
            spark.age += dt;
            if (spark.age >= spark.life) sparks.RemoveAt(i);
            else sparks[i] = spark;
        }
        SetVerticesDirty();
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    private void Emit(Vector2 origin, Color tint, int count, float speed, float horizontalBias)
    {
        for (int i = 0; i < count && sparks.Count < 96; i++)
        {
            float angle = Range(0f, Mathf.PI * 2f);
            var direction = new Vector2(Mathf.Cos(angle) + horizontalBias * .6f, Mathf.Sin(angle)).normalized;
            sparks.Add(new Spark
            {
                origin = origin + new Vector2(Range(-3f,3f), Range(-3f,3f)),
                velocity = direction * speed * Range(.45f,1f),
                tint = Color.Lerp(tint, Ivory, Range(0f,.65f)),
                age = 0,
                life = Range(.26f,.75f),
                size = Range(4f,10f),
                rotation = Range(0f,180f)
            });
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!hasMeter) return;

        float x = Left + Width * progress;
        if (gainAmount > .001f)
        {
            // Short moving highlights remain clipped to the earned part of the meter.
            for (int i = 0; i < 4; i++)
            {
                float center = Left + Mathf.Repeat(time * 148f + i * 58f, Width);
                float start = Mathf.Max(Left, center - 32f);
                float end = Mathf.Min(x, center + 16f);
                if (end <= start) continue;
                Streak(vh, new Vector2(start,reelY), new Vector2(end,reelY), 10f, Alpha(Gold, gainAmount * .85f));
            }
            Star(vh, new Vector2(x,reelY), 12f + 3f * Mathf.Sin(time * 24f), 0f, Alpha(Ivory,gainAmount));
            Segment(vh, new Vector2(x,reelY-9f), new Vector2(x,reelY+9f), 2f, Alpha(Gold,gainAmount));
        }

        if (rushAmount > .001f)
        {
            float intensity = rushAmount * (.6f + .4f * Mathf.Sin(time * 18f));
            float needle = Left + Width * tension;
            // Directional marks are outside the green safe band, so the real pointer is always visible.
            for (int i = 0; i < 3; i++)
            {
                float shift = Mathf.Repeat(time * 96f + i * 18f, 48f);
                float l = Left + 8f + shift;
                float r = Left + Width - 8f - shift;
                Chevron(vh, new Vector2(l,tensionY), -1f, Alpha(Ember,intensity));
                Chevron(vh, new Vector2(r,tensionY), 1f, Alpha(Ember,intensity));
            }
            Ring(vh, new Vector2(needle,tensionY), 10f + 4f * Mathf.Repeat(time*3f,1f), 1.3f, Alpha(Ember,intensity*.9f));
            Streak(vh, new Vector2(x,reelY), new Vector2(Mathf.Min(Left+Width,x+25f),reelY), 5f, Alpha(Red,intensity));
        }

        if (result && resultAge < 1.1f)
        {
            float t = Mathf.Clamp01(resultAge / 1.1f);
            float fade = 1f - t;
            Color color = landed ? Gold : Ember;
            Vector2 head = new Vector2(Left + Width * progress,reelY);
            Ring(vh, head, Mathf.Lerp(6f,58f,t), 2.5f * fade + .5f, Alpha(color,fade*.9f));
            if (landed)
            {
                float sweep = Mathf.Lerp(Left, Left + Width + 45f, Mathf.Clamp01(resultAge / .55f));
                float a = Mathf.Max(Left, sweep - 48f);
                float b = Mathf.Min(Left + Width, sweep);
                if (b > a) Streak(vh, new Vector2(a,reelY), new Vector2(b,reelY), 11f, Alpha(Ivory,fade*.9f));
            }
            if (hasIcon)
            {
                Vector2 center = new Vector2(-160f,-48f);
                Ring(vh, center, Mathf.Lerp(25f,55f,t), 2f, Alpha(Gold,fade));
                Ring(vh, center, Mathf.Lerp(16f,43f,t), 1.1f, Alpha(Ivory,fade*.7f));
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * Mathf.PI / 3f + .35f;
                    Vector2 dir = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    Segment(vh, center + dir * (32f + t*12f), center + dir * (44f+t*17f), 1.6f, Alpha(Gold,fade));
                }
            }
        }

        foreach (var spark in sparks)
        {
            float t = spark.age / spark.life;
            var position = spark.origin + spark.velocity * spark.age + Vector2.down * (35f * spark.age * spark.age);
            float size = spark.size * (1f - .55f * t);
            Star(vh, position, size, spark.rotation + 100f * t, Alpha(spark.tint, 1f - t));
        }
    }

    private static Color Alpha(Color c,float alpha)
    {
        c.a *= Mathf.Clamp01(alpha);
        return c;
    }

    private static void Chevron(VertexHelper vh, Vector2 p, float direction, Color c)
    {
        Vector2 tip = p + new Vector2(direction * 4f,0f);
        Segment(vh,p + new Vector2(-direction*3f,4f),tip,1.5f,c);
        Segment(vh,p + new Vector2(-direction*3f,-4f),tip,1.5f,c);
    }

    private static void Ring(VertexHelper vh,Vector2 center,float radius,float width,Color c)
    {
        for (int i=0;i<28;i++)
        {
            float a = i * Mathf.PI * 2f / 28f, b = (i+1) * Mathf.PI * 2f / 28f;
            Segment(vh, center + new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,
                center + new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius,width,c);
        }
    }

    private static void Star(VertexHelper vh,Vector2 p,float size,float degrees,Color c)
    {
        int index = vh.currentVertCount;
        vh.AddVert(p,c,Vector2.zero);
        float rotation = degrees * Mathf.Deg2Rad;
        for (int i=0;i<8;i++)
        {
            float angle = rotation + i * Mathf.PI * .25f;
            float radius = i % 2 == 0 ? size : size * .25f;
            vh.AddVert(p + new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,c,Vector2.zero);
        }
        for(int i=0;i<8;i++) vh.AddTriangle(index,index+1+i,index+1+(i+1)%8);
    }

    private static void Segment(VertexHelper vh,Vector2 a,Vector2 b,float width,Color c)
    {
        if ((b-a).sqrMagnitude < .001f) return;
        Vector2 normal = Vector2.Perpendicular((b-a).normalized) * width * .5f;
        Quad(vh,a-normal,a+normal,b+normal,b-normal,c,c);
    }

    private static void Streak(VertexHelper vh,Vector2 a,Vector2 b,float width,Color c)
    {
        if ((b-a).sqrMagnitude < .001f) return;
        Vector2 mid = Vector2.Lerp(a,b,.64f);
        Vector2 normal = Vector2.Perpendicular((b-a).normalized) * width * .5f;
        Quad(vh,a-normal,a+normal,mid+normal,mid-normal,Alpha(c,0f),c);
        Quad(vh,mid-normal,mid+normal,b+normal,b-normal,c,Alpha(c,0f));
    }

    private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color left, Color right)
    {
        int index=vh.currentVertCount;
        vh.AddVert(a,left,Vector2.zero);
        vh.AddVert(b,left,Vector2.zero);
        vh.AddVert(c,right,Vector2.zero);
        vh.AddVert(d,right,Vector2.zero);
        vh.AddTriangle(index,index+1,index+2);
        vh.AddTriangle(index,index+2,index+3);
    }
}
