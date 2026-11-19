using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// TEMP (W3-1/W3-2 verification only): replays a scripted keyboard/mouse timeline through
// virtual Input System devices and records per-frame movement and camera samples.
// Added at runtime from the Editor (never saved into a scene); remove after the measurements.
[DefaultExecutionOrder(10000)]
public sealed class PlayerMovementProbe_TEMP : MonoBehaviour
{
    public struct Sample
    {
        public float Time, Dt, ScreenX, ScreenY, Speed, PosY, CamDist, ViewX, ViewY, VerticalVelocity, CamClearance;
        public bool CursorLocked, JumpTapped;
        public Vector3 Pos, CamPos;
        public bool Grounded, JumpHeld;
        public string State;
    }

    private struct Step
    {
        public float At;
        public Key[] Keys;
        public bool RightMouse, LeftMouse;
        public Vector2 MouseDelta;
        public float Scroll;
        public int HitchMs;
        public float EdgeJumpDelay;   // tap Space this long after walking off a ledge (-1 = off)
        public float BufferJumpLead;  // tap Space when the estimated time to land is below this (-1 = off)
    }

    private float groundY;
    private float airborneSince = -1f;
    private bool armedEdgeJump, armedBufferJump, tapThisFrame, tappedOnce;
    private string lastState = "";

    public static string LastReport = "";
    public static bool Running;
    public static readonly List<Sample> Samples = new List<Sample>();

    private readonly List<Step> steps = new List<Step>();
    private PlayerController player;
    private Camera cam;
    private Keyboard keyboard;
    private Mouse mouse;
    private float elapsed;
    private float duration;
    private int stepIndex;
    private Step current;
    private Vector3 lastPos;
    private bool started;

    // timeline: "t=keys[,rmb][,dx=..][,dy=..][,wheel=..]; ..." e.g. "0=W; 3.5=" (keys: W A S D Space LeftShift LeftCtrl E)
    public static PlayerMovementProbe_TEMP Run(string timeline, float totalSeconds)
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player == null) { LastReport = "no PlayerController"; return null; }
        var old = player.GetComponent<PlayerMovementProbe_TEMP>();
        if (old != null) Destroy(old);
        var probe = player.gameObject.AddComponent<PlayerMovementProbe_TEMP>();
        probe.Parse(timeline);
        probe.duration = totalSeconds;
        Samples.Clear();
        LastReport = "";
        Running = true;
        return probe;
    }

    private void Parse(string timeline)
    {
        foreach (var raw in timeline.Split(';'))
        {
            var part = raw.Trim();
            if (part.Length == 0) continue;
            int eq = part.IndexOf('=');
            var step = new Step { At = float.Parse(part.Substring(0, eq), CultureInfo.InvariantCulture), EdgeJumpDelay = -1f, BufferJumpLead = -1f };
            var keys = new List<Key>();
            foreach (var tokenRaw in part.Substring(eq + 1).Split(','))
            {
                var token = tokenRaw.Trim();
                if (token.Length == 0) continue;
                if (token == "rmb") step.RightMouse = true;
                else if (token == "lmb") step.LeftMouse = true;
                else if (token.StartsWith("dx=")) step.MouseDelta.x = float.Parse(token.Substring(3), CultureInfo.InvariantCulture);
                else if (token.StartsWith("dy=")) step.MouseDelta.y = float.Parse(token.Substring(3), CultureInfo.InvariantCulture);
                else if (token.StartsWith("wheel=")) step.Scroll = float.Parse(token.Substring(6), CultureInfo.InvariantCulture);
                else if (token.StartsWith("hitch=")) step.HitchMs = int.Parse(token.Substring(6), CultureInfo.InvariantCulture);
                else if (token.StartsWith("edgejump=")) step.EdgeJumpDelay = float.Parse(token.Substring(9), CultureInfo.InvariantCulture);
                else if (token.StartsWith("bufjump=")) step.BufferJumpLead = float.Parse(token.Substring(8), CultureInfo.InvariantCulture);
                else keys.Add((Key)System.Enum.Parse(typeof(Key), token, true));
            }
            step.Keys = keys.ToArray();
            steps.Add(step);
        }
        steps.Sort((a, b) => a.At.CompareTo(b.At));
    }

    private void Start()
    {
        player = GetComponent<PlayerController>();
        cam = Camera.main;
        keyboard = InputSystem.AddDevice<Keyboard>("TEMP_ProbeKeyboard");
        mouse = InputSystem.AddDevice<Mouse>("TEMP_ProbeMouse");
        lastPos = transform.position;
        groundY = transform.position.y;
        started = true;
    }

    private void Update()
    {
        if (!started) return;
        while (stepIndex < steps.Count && steps[stepIndex].At <= elapsed)
        {
            current = steps[stepIndex];
            stepIndex++;
            // Deterministic frame-time spike so before/after runs see the same hitch.
            if (current.HitchMs > 0)
                System.Threading.Thread.Sleep(current.HitchMs);
            if (current.EdgeJumpDelay >= 0f) armedEdgeJump = true;
            if (current.BufferJumpLead >= 0f) armedBufferJump = true;
        }

        // Scripted Space taps relative to the character's own state (coyote / buffer tests).
        tapThisFrame = false;
        string state = player.CurrentStateName;
        if (state == "Airborne" && lastState != "Airborne") airborneSince = elapsed;
        if (state != "Airborne") airborneSince = -1f;
        if (armedEdgeJump && !tappedOnce && airborneSince >= 0f && player.VerticalVelocity <= 0f &&
            elapsed - airborneSince >= current.EdgeJumpDelay)
        { tapThisFrame = true; tappedOnce = true; }
        if (armedBufferJump && !tappedOnce && state == "Airborne" && player.VerticalVelocity < 0f)
        {
            float height = transform.position.y - groundY;
            float timeToLand = height / Mathf.Max(0.01f, -player.VerticalVelocity);
            if (timeToLand <= current.BufferJumpLead) { tapThisFrame = true; tappedOnce = true; }
        }
        lastState = state;

        var keyList = new List<Key>(current.Keys ?? new Key[0]);
        if (tapThisFrame) keyList.Add(Key.Space);
        var kState = new KeyboardState(keyList.ToArray());
        InputSystem.QueueStateEvent(keyboard, kState);
        var mState = new MouseState
        {
            delta = current.MouseDelta,
            scroll = new Vector2(0f, current.Scroll),
            position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
        };
        mState = mState.WithButton(MouseButton.Right, current.RightMouse);
        mState = mState.WithButton(MouseButton.Left, current.LeftMouse);
        InputSystem.QueueStateEvent(mouse, mState);
        if (current.Scroll != 0f) current.Scroll = 0f; // one notch per step
    }

    private void LateUpdate()
    {
        if (!started) return;
        float dt = Time.deltaTime;
        var pos = transform.position;
        var focus = pos + Vector3.up * 0.6f;
        var sp = cam != null ? cam.WorldToScreenPoint(focus) : Vector3.zero;
        var vp = cam != null ? cam.WorldToViewportPoint(focus) : Vector3.zero;
        var planar = new Vector2(pos.x - lastPos.x, pos.z - lastPos.z).magnitude;
        Samples.Add(new Sample
        {
            Time = elapsed, Dt = dt, Pos = pos, PosY = pos.y,
            CamPos = cam != null ? cam.transform.position : Vector3.zero,
            ScreenX = sp.x, ScreenY = sp.y, ViewX = vp.x, ViewY = vp.y,
            Speed = dt > 0f ? planar / dt : 0f,
            CamDist = cam != null ? Vector3.Distance(cam.transform.position, focus) : 0f,
            Grounded = player.IsGrounded,
            VerticalVelocity = player.VerticalVelocity,
            State = player.CurrentStateName,
            CamClearance = cam != null ? Clearance(cam.transform.position) : 0f,
            CursorLocked = Cursor.lockState == CursorLockMode.Locked,
            JumpTapped = tapThisFrame
        });
        lastPos = pos;
        elapsed += dt;
        if (elapsed >= duration)
            Finish();
    }

    private void Finish()
    {
        started = false;
        Running = false;
        if (keyboard != null) InputSystem.RemoveDevice(keyboard);
        if (mouse != null) InputSystem.RemoveDevice(mouse);
        LastReport = "samples " + Samples.Count;
        Destroy(this);
    }

    private void OnDestroy()
    {
        if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
        if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
        Running = false;
    }

    // Stats over samples whose time is within [from, to).
    public static string Stats(float from, float to)
    {
        var sx = new List<float>(); var sy = new List<float>(); var spd = new List<float>(); var dts = new List<float>();
        int flips = 0; bool? last = null;
        foreach (var s in Samples)
        {
            if (s.Time < from || s.Time >= to) continue;
            sx.Add(s.ScreenX); sy.Add(s.ScreenY); spd.Add(s.Speed); dts.Add(s.Dt);
            if (last.HasValue && last.Value != s.Grounded) flips++;
            last = s.Grounded;
        }
        if (sx.Count < 5) return "too few samples";
        var d2 = new List<float>();
        for (int i = 2; i < sx.Count; i++)
        {
            float ax = sx[i] - 2f * sx[i - 1] + sx[i - 2];
            float ay = sy[i] - 2f * sy[i - 1] + sy[i - 2];
            d2.Add(Mathf.Sqrt(ax * ax + ay * ay));
        }
        var sb = new StringBuilder();
        sb.Append("frames ").Append(sx.Count);
        sb.Append(" | dt mean ").Append((Mean(dts) * 1000f).ToString("F1")).Append("ms sd ").Append((Std(dts) * 1000f).ToString("F1"));
        sb.Append(" | screen 2nd-diff mean ").Append(Mean(d2).ToString("F2")).Append("px sd ").Append(Std(d2).ToString("F2")).Append(" max ").Append(Max(d2).ToString("F2"));
        sb.Append(" | screen x range ").Append((Max(sx) - Min(sx)).ToString("F1")).Append(" y range ").Append((Max(sy) - Min(sy)).ToString("F1"));
        float m = Mean(spd);
        sb.Append(" | speed mean ").Append(m.ToString("F2")).Append(" cv ").Append((m > 0 ? Std(spd) / m : 0).ToString("F3"));
        sb.Append(" | grounded flips ").Append(flips);
        return sb.ToString();
    }

    public static string Dump(float from, float to, int every)
    {
        var sb = new StringBuilder();
        int i = 0;
        foreach (var s in Samples)
        {
            if (s.Time < from || s.Time >= to) continue;
            if (i++ % every != 0) continue;
            sb.Append(s.Time.ToString("F3")).Append(' ').Append(s.State).Append(" y=").Append(s.PosY.ToString("F3"))
              .Append(" vy=").Append(s.VerticalVelocity.ToString("F2")).Append(" spd=").Append(s.Speed.ToString("F2"))
              .Append(" g=").Append(s.Grounded ? 1 : 0).Append(" vp=(").Append(s.ViewX.ToString("F3")).Append(',').Append(s.ViewY.ToString("F3"))
              .Append(") cam=").Append(s.CamDist.ToString("F2")).Append('\n');
        }
        return sb.ToString();
    }

    // Distance from the camera to the nearest non-player collider surface (within 2 m).
    private float Clearance(Vector3 p)
    {
        float best = 2f;
        foreach (var c in Physics.OverlapSphere(p, 2f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.transform.IsChildOf(transform)) continue;
            if (c is MeshCollider mc && !mc.convex) continue; // ClosestPoint unsupported
            best = Mathf.Min(best, Vector3.Distance(p, c.ClosestPoint(p)));
        }
        return best;
    }

    private static float Mean(List<float> v) { float s = 0; foreach (var x in v) s += x; return s / v.Count; }
    private static float Std(List<float> v) { float m = Mean(v), s = 0; foreach (var x in v) s += (x - m) * (x - m); return Mathf.Sqrt(s / v.Count); }
    private static float Max(List<float> v) { float r = float.MinValue; foreach (var x in v) r = Mathf.Max(r, x); return r; }
    private static float Min(List<float> v) { float r = float.MaxValue; foreach (var x in v) r = Mathf.Min(r, x); return r; }
}
