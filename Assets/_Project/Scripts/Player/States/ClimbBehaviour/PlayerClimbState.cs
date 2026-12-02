using UnityEngine;

public class PlayerClimbState : State<PlayerController>
{
    private const float Clearance = 0.025f;
    private const float PositionTolerance = 0.005f;
    private const float InputDeadZone = 0.01f;
    private const float DropAwaySpeed = 1.2f;

    private ClimbableSurface target;
    private RaidDoor door;
    private Vector3 climbDirection;
    private bool isMantling;
    private Vector3 mantleTargetFeet;
    private float mantleSpeed;
    private float mantleTimeLeft;

    public PlayerClimbState(PlayerController owner) : base(owner) { }
    public override string Name => "Climb";
    internal float ActiveMantleDuration => isMantling && target != null ? target.MantleDuration : 0f;

    internal void SetTarget(ClimbableSurface target, Vector3 direction)
    {
        this.target = target;
        climbDirection = direction;
    }

    public override void Enter(State<PlayerController> previous)
    {
        Owner.VerticalVelocity = 0f;
        Owner.HorizontalVelocity = Vector3.zero;
        isMantling = false;
        door = target != null ? target.GetComponentInParent<RaidDoor>() : null;
        if (door != null) Owner.StartDoorGrip(door);
    }

    public override void Tick(float deltaTime)
    {
        if (target == null || !target.isActiveAndEnabled ||
            target.BoxCollider == null || !target.BoxCollider.enabled)
        {
            LeaveWall();
            return;
        }

        Owner.FaceClimbWall(climbDirection, deltaTime);
        if (door != null && !Owner.TickDoorGrip(deltaTime))
        {
            LeaveWall(-climbDirection * 0.7f);
            return;
        }
        if (Owner.CurrentInput.SneakHeld)
        {
            LeaveWall(-climbDirection * DropAwaySpeed);
            return;
        }

        if (Owner.CurrentInput.JumpPressed)
        {
            float jumpSpeed = target.JumpOffSpeed;
            LeaveWall(-climbDirection * jumpSpeed, jumpSpeed * 0.5f);
            return;
        }

        if (isMantling)
        {
            MoveToMantleTarget(deltaTime);
            return;
        }

        BoxCollider wall = target.BoxCollider;
        if (!IsWithinReach(wall))
        {
            LeaveWall();
            return;
        }

        Vector2 input = Owner.CurrentInput.Move;
        bool movingUp = input.y > InputDeadZone;
        bool movingDown = input.y < -InputDeadZone;
        if (movingUp && TryBeginMantle())
            return;

        Vector3 right = Vector3.Cross(Vector3.up, climbDirection);
        Vector3 feet = Owner.FeetPosition;
        float vertical = input.y * target.ClimbSpeed * deltaTime;
        if (movingUp)
            vertical = Mathf.Min(vertical, Mathf.Max(0f, target.TopY + Clearance - feet.y));
        if (door != null)
            vertical = Mathf.Min(vertical, Mathf.Max(0f, Owner.DoorGripCeiling - feet.y));

        Vector3 lateral = right * (input.x * target.ClimbSpeed * target.LateralSpeedRatio * deltaTime);
        lateral = LimitLateralMovement(wall, feet, lateral);
        var flags = Owner.MoveForClimb(lateral + Vector3.up * vertical);
        if (movingDown && ((flags & CollisionFlags.Below) != 0 || Owner.IsGrounded))
        {
            Machine.ChangeState<PlayerGroundedState>();
            return;
        }

        if (movingUp)
            TryBeginMantle();
    }

    private bool IsWithinReach(BoxCollider wall)
    {
        var bounds = wall.bounds;
        var origin = Owner.FeetPosition;
        if (origin.y + Owner.CapsuleHeight < bounds.min.y)
            return false;

        float inset = Mathf.Min(Clearance, bounds.extents.y);
        origin.y = Mathf.Clamp(origin.y + Owner.CapsuleRadius, bounds.min.y + inset, bounds.max.y - inset);
        return wall.Raycast(new Ray(origin, climbDirection), out _, Owner.CapsuleRadius + 0.1f);
    }

    private Vector3 LimitLateralMovement(BoxCollider wall, Vector3 feet, Vector3 lateral)
    {
        var tr = wall.transform;
        Vector3 inward = tr.InverseTransformDirection(climbDirection);
        bool isXFace = Mathf.Abs(inward.x) > Mathf.Abs(inward.z);
        Vector3 localFeet = tr.InverseTransformPoint(feet) - wall.center;
        Vector3 localDelta = tr.InverseTransformVector(lateral);
        Vector3 halfSize = wall.size * 0.5f;
        if (isXFace)
        {
            localDelta.z = Mathf.Clamp(localFeet.z + localDelta.z, -halfSize.z, halfSize.z) - localFeet.z;
        }
        else
        {
            localDelta.x = Mathf.Clamp(localFeet.x + localDelta.x, -halfSize.x, halfSize.x) - localFeet.x;
        }

        return tr.TransformVector(localDelta);
    }

    private bool TryBeginMantle()
    {
        if (door != null) return false;
        if (Owner.FeetY + PositionTolerance < target.TopY)
            return false;

        Vector3 feet = GetMantleFeet();
        if (!Owner.CanStandAt(feet))
            return false;

        Vector3 offset = feet - Owner.FeetPosition;
        float travel = Mathf.Abs(offset.y) + Vector3.ProjectOnPlane(offset, Vector3.up).magnitude;
        mantleTargetFeet = feet;
        mantleSpeed = Mathf.Max(PositionTolerance, travel) / target.MantleDuration;
        mantleTimeLeft = target.MantleDuration * 2f;
        isMantling = true;
        return true;
    }

    private Vector3 GetMantleFeet()
    {
        if (target.TopAnchor != null)
            return target.TopAnchor.position + Vector3.up * Clearance;

        BoxCollider box = target.BoxCollider;
        var tr = box.transform;
        Vector3 halfSize = box.size * 0.5f;
        Vector3 edge = tr.InverseTransformPoint(Owner.FeetPosition) - box.center;
        Vector3 inward = tr.InverseTransformDirection(climbDirection);
        edge.y = halfSize.y;
        if (Mathf.Abs(inward.x) > Mathf.Abs(inward.z))
        {
            edge.x = -Mathf.Sign(inward.x) * halfSize.x;
            edge.z = Mathf.Clamp(edge.z, -halfSize.z, halfSize.z);
        }
        else
        {
            edge.x = Mathf.Clamp(edge.x, -halfSize.x, halfSize.x);
            edge.z = -Mathf.Sign(inward.z) * halfSize.z;
        }

        Vector3 topEdgePoint = tr.TransformPoint(box.center + edge);
        return topEdgePoint + climbDirection * (Owner.CapsuleRadius * 0.5f) + Vector3.up * Clearance;
    }

    private void MoveToMantleTarget(float deltaTime)
    {
        Vector3 currentFeet = Owner.FeetPosition;
        Vector3 nextTarget = mantleTargetFeet;
        // Clear the top edge before moving into the wall.
        if (currentFeet.y < mantleTargetFeet.y - PositionTolerance)
            nextTarget = new Vector3(currentFeet.x, mantleTargetFeet.y, currentFeet.z);

        Vector3 nextFeet = Vector3.MoveTowards(currentFeet, nextTarget, mantleSpeed * deltaTime);
        Owner.MoveForClimb(nextFeet - currentFeet);
        if ((Owner.FeetPosition - mantleTargetFeet).sqrMagnitude <= PositionTolerance * PositionTolerance)
        {
            var flags = Owner.MoveForClimb(Vector3.down * (Clearance + PositionTolerance));
            if ((flags & CollisionFlags.Below) != 0 || Owner.IsGrounded)
                Machine.ChangeState<PlayerGroundedState>();
            else
                LeaveWall();
            return;
        }

        mantleTimeLeft -= deltaTime;
        if (mantleTimeLeft <= 0f)
            LeaveWall();
    }

    private void LeaveWall(Vector3 horizontalVelocity = default, float verticalVelocity = 0f)
    {
        Owner.LeaveClimb(horizontalVelocity, verticalVelocity);
    }

    public override void Exit(State<PlayerController> next)
    {
        if (door != null) Owner.EndDoorGrip();
        door = null;
        Owner.Climber?.ClearClimbContact();
        target = null;
    }
}
