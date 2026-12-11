using UnityEngine;
using Vtcong.Core;

namespace Vtcong.MultiLeg
{
    public class SurfaceMotor : CustomBehaviour, IUpdateBehaviour
    {
        [Header("Move")]
        [SerializeField] float moveSpeed = 1.2f;
        [SerializeField] float acceleration = 6f;
        [SerializeField] float turnSpeed = 220f;

        [Header("Steer")]
        [SerializeField, Tooltip("Chỉ bò về phía đầu và rẽ theo bán kính, không xoay tại chỗ (sâu, rết, rắn). Tắt: đi ngang, đi lùi, xoay tại chỗ được")]
        bool forwardOnly;
        [SerializeField, Tooltip("Bán kính vòng rẽ nhỏ nhất khi bò về phía đầu")] float turnRadius = 0.3f;
        [SerializeField, Range(0f, 1f), Tooltip("Tốc độ (so với Move Speed) tự bò vòng để quay theo hướng khoá (camera) khi không có input")]
        float alignCreep = 0.4f;
        [SerializeField, Range(0.05f, 1f), Tooltip("Bán kính rẽ khi tự quay theo hướng khoá (camera) không có input, so với Turn Radius. Nhỏ = quay gần tại chỗ, 1 = vòng rộng như khi bò")]
        float alignRadius = 0.35f;
        [SerializeField, Tooltip("Quãng bò thẳng tối đa sau khi quay xong để thân duỗi theo (thường bằng chiều dài thân), cộng dồn theo góc đã quay: quay 120 độ trở lên mới dùng hết")] float straightenDistance;
        [SerializeField, Range(0f, 1f), Tooltip("Tốc độ bò lùi (so với Move Speed) khi đang khoá hướng camera mà input ngược hướng khoá, đầu vẫn hướng về camera. 0 = tắt, quay đầu bò vòng như cũ")]
        float reverseSpeed = 0.6f;
        [SerializeField, Tooltip("Thân nhiều đốt, dùng để đo độ gập khi duỗi thân sau lúc quay. Trống = tìm trong con; không có thì chỉ quay, không duỗi")]
        SegmentTrail trail;

        [Header("Surface")]
        [SerializeField] LayerMask surfaceMask = ~(1 << 2);
        [SerializeField] float probeHeight = 0.4f;
        [SerializeField] float probeDepth = 0.6f;
        [SerializeField] float probeSpread = 0.3f;
        [SerializeField] float alignSpeed = 8f;
        [SerializeField] float snapSpeed = 14f;
        [SerializeField] float gravity = 9.81f;

        [Header("Climb")]
        [SerializeField] bool climbWalls;
        [SerializeField, Range(0f, 89f)] float maxWalkAngle = 45f;
        [SerializeField] float wallProbeDistance = 0.35f;

        const float AlignAngle = 8f;
        const float AlignDoneAngle = 1f;
        const float AlignHoldTime = 0.25f;
        const float AlignRampAngle = 30f;
        const float AlignMinRamp = 0.15f;
        const float StraightenAngle = 120f;
        const float StraightenRamp = 0.15f;
        const float BendDoneAngle = 4f;
        const float BendRampAngle = 30f;

        Vector3 moveInput, facingInput, velocity, fallVelocity, surfacePoint;
        Vector3 surfaceNormal = Vector3.up;
        bool hasFacing, aligning;
        float straighten, alignHold;

        public bool ClimbWalls { get => climbWalls; set => climbWalls = value; }
        public float MoveSpeed { get => moveSpeed; set => moveSpeed = Mathf.Max(0f, value); }
        public float WallProbeDistance { get => wallProbeDistance; set => wallProbeDistance = Mathf.Max(0.05f, value); }
        public bool ForwardOnly { get => forwardOnly; set => forwardOnly = value; }
        public float TurnRadius { get => turnRadius; set => turnRadius = Mathf.Max(0.01f, value); }
        public float StraightenDistance { get => straightenDistance; set => straightenDistance = Mathf.Max(0f, value); }
        public float ReverseSpeed { get => reverseSpeed; set => reverseSpeed = Mathf.Clamp01(value); }
        public float AlignRadius { get => alignRadius; set => alignRadius = Mathf.Clamp(value, 0.05f, 1f); }
        public SegmentTrail Trail { get => trail; set => trail = value; }
        public bool IsReversing { get; private set; }
        public bool IsAligning => aligning;
        public bool IsGrounded { get; private set; }
        public Vector3 Velocity => velocity;
        public Vector3 SurfaceNormal => surfaceNormal;
        public Vector3 SurfacePoint => surfacePoint;

        #region Control

        // nhận hướng di chuyển trên mặt phẳng ngang world, độ dài tối đa 1; motor xoay hướng này theo mặt đang bám
        public void SetMoveInput(Vector3 worldDirection) => moveInput = Vector3.ClampMagnitude(worldDirection, 1f);

        // khoá hướng thân theo một hướng trên mặt phẳng ngang world (vd hướng camera); di chuyển vẫn theo input nên đi ngang, đi lùi được
        public void SetFacing(Vector3 worldDirection)
        {
            worldDirection.y = 0f;
            hasFacing = worldDirection.sqrMagnitude > 1e-6f;
            facingInput = hasFacing ? worldDirection.normalized : Vector3.zero;
        }

        // bỏ khoá hướng, thân lại quay theo hướng đi
        public void ClearFacing() => hasFacing = false;

        public bool HasFacing => hasFacing;

        // dừng ngay, xoá vận tốc
        public void Stop()
        {
            moveInput = Vector3.zero;
            velocity = Vector3.zero;
            fallVelocity = Vector3.zero;
        }

        // đặt vị trí và hướng mới, áp ngay vào mặt bên dưới
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            Stop();
            Step(0f);
        }

        #endregion

        #region Update

        // tìm thân nhiều đốt trong con khi chưa gán
        void OnValidate()
        {
            if (!trail) trail = GetComponentInChildren<SegmentTrail>(true);
        }

        // thân được thêm bằng code sau motor thì tìm lại lúc bắt đầu
        protected override void OnBehaviourStart()
        {
            if (!trail) trail = GetComponentInChildren<SegmentTrail>(true);
        }

        // di chuyển, xoay và bám mặt mỗi frame
        public void OnBehaviourUpdate(float dt)
        {
            if (dt <= 0f) return;
            Step(dt);
        }

        // một bước mô phỏng: vận tốc, quay hướng, dò mặt rồi bám
        void Step(float dt)
        {
            var t = transform;
            t.GetPositionAndRotation(out var pos, out var rot);
            var up = rot * Vector3.up;

            var toSurface = Vector3.Dot(up, Vector3.up) > -0.98f ? Quaternion.FromToRotation(Vector3.up, up) : Quaternion.AngleAxis(180f, rot * Vector3.right);
            var input = Vector3.ProjectOnPlane(toSurface * moveInput, up);
            var amount = Mathf.Min(1f, moveInput.magnitude);
            input = input.sqrMagnitude > 1e-6f ? input.normalized * amount : Vector3.zero;
            var facing = hasFacing ? Vector3.ProjectOnPlane(toSurface * facingInput, up) : Vector3.zero;
            if (forwardOnly) Steer(ref rot, up, input, amount, facing, dt);
            else
            {
                velocity = Vector3.MoveTowards(Vector3.ProjectOnPlane(velocity, up), input * moveSpeed, acceleration * moveSpeed * dt);
                var heading = facing.sqrMagnitude > 1e-4f ? facing : input.sqrMagnitude > 0.01f ? input : Vector3.zero;
                if (heading != Vector3.zero)
                {
                    var forward = rot * Vector3.forward;
                    var look = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, up), up);
                    rot = Quaternion.RotateTowards(look, Quaternion.LookRotation(heading, up), turnSpeed * dt);
                }
            }

            for (var i = 0; i < 2 && velocity.sqrMagnitude > 1e-8f; i++)
                if (!BlockWall(pos, up, ref velocity)) break;
            pos += velocity * dt;

            if (ProbeSurface(pos, rot, out var point, out var normal))
            {
                IsGrounded = true;
                fallVelocity = Vector3.zero;
                surfaceNormal = normal;
                surfacePoint = point;
                var k = dt > 0f ? 1f - Mathf.Exp(-alignSpeed * dt) : 1f;
                var newUp = Vector3.Slerp(up, normal, k);
                rot = Quaternion.FromToRotation(up, newUp) * rot;
                var s = dt > 0f ? 1f - Mathf.Exp(-snapSpeed * dt) : 1f;
                pos -= normal * (Vector3.Dot(pos - point, normal) * s);
            }
            else
            {
                IsGrounded = false;
                fallVelocity += Vector3.down * (gravity * dt);
                pos += fallVelocity * dt;
                var k = 1f - Mathf.Exp(-alignSpeed * 0.5f * dt);
                rot = Quaternion.FromToRotation(up, Vector3.Slerp(up, Vector3.up, k)) * rot;
            }
            t.SetPositionAndRotation(pos, rot);
        }

        // bò về phía đầu theo input; input ngược hướng khoá (camera) thì bò lùi, đầu vẫn quay về phía khoá; không có input thì tự quay theo hướng khoá rồi duỗi thân; góc quay mỗi frame giới hạn theo tốc độ / bán kính nên phải bò vòng mới quay được
        void Steer(ref Quaternion rot, Vector3 up, Vector3 input, float amount, Vector3 facing, float dt)
        {
            var forward = Vector3.ProjectOnPlane(rot * Vector3.forward, up).normalized;
            var current = Vector3.Dot(velocity, forward);
            var desired = Vector3.zero;
            var target = 0f;
            var radius = turnRadius;
            IsReversing = false;
            if (input.sqrMagnitude > 1e-6f)
            {
                IsReversing = reverseSpeed > 0f && facing.sqrMagnitude > 1e-4f && Vector3.Dot(input.normalized, facing.normalized) < -0.1f;
                desired = IsReversing ? -input.normalized : input.normalized;
                target = (IsReversing ? -reverseSpeed : 1f) * amount * moveSpeed;
                ResetAlign();
            }
            else if (facing.sqrMagnitude > 1e-4f && Align(forward, up, facing, current, dt, out target))
            {
                desired = facing.normalized;
                radius = turnRadius * alignRadius;
            }
            else if (facing.sqrMagnitude <= 1e-4f) ResetAlign();

            var speed = Mathf.MoveTowards(current, target, acceleration * moveSpeed * dt);
            if (desired != Vector3.zero)
            {
                var maxTurn = Mathf.Min(turnSpeed, Mathf.Rad2Deg * Mathf.Max(Mathf.Abs(speed), moveSpeed * 0.1f) / radius);
                var look = Quaternion.LookRotation(forward, up);
                rot = Quaternion.RotateTowards(look, Quaternion.LookRotation(desired, up), maxTurn * dt);
                if (aligning) straighten = Mathf.Min(straightenDistance, straighten + straightenDistance * Quaternion.Angle(look, rot) / StraightenAngle);
                forward = rot * Vector3.forward;
            }
            velocity = forward * speed;
        }

        // tự quay theo hướng khoá: lệch quá AlignAngle thì quay, chỉ coi là xong khi đúng hướng liên tục AlignHoldTime (camera xoay đều không bị ngắt); quay xong thì bò thẳng tiêu quãng duỗi đã cộng tới khi thân hết gập; trả về false khi đứng yên
        bool Align(Vector3 forward, Vector3 up, Vector3 facing, float current, float dt, out float target)
        {
            var angle = Vector3.Angle(forward, facing);
            if (angle > AlignAngle) aligning = true;
            alignHold = aligning && angle < AlignDoneAngle ? alignHold + dt : 0f;
            if (alignHold >= AlignHoldTime) aligning = false;
            var bend = trail ? trail.Bend(up) : 0f;
            var straightening = !aligning && straighten > 0f && bend > BendDoneAngle;
            target = 0f;
            if (!aligning && !straightening)
            {
                straighten = 0f;
                return false;
            }
            var ramp = aligning ? angle / AlignRampAngle : Mathf.Min(bend / BendRampAngle, straighten / Mathf.Max(straightenDistance * StraightenRamp, 1e-3f));
            target = alignCreep * moveSpeed * Mathf.Clamp(ramp, AlignMinRamp, 1f);
            if (straightening) straighten = Mathf.Max(0f, straighten - Mathf.Abs(current) * dt);
            return true;
        }

        // bỏ trạng thái tự quay và quãng duỗi đang chờ
        void ResetAlign()
        {
            aligning = false;
            alignHold = 0f;
            straighten = 0f;
        }

        // khi không leo, tường dốc phía trước chặn vận tốc, chỉ giữ phần trượt dọc tường; trả về true khi bị chặn
        bool BlockWall(Vector3 pos, Vector3 up, ref Vector3 vel)
        {
            var dir = vel.normalized;
            if (!SurfaceProbe.Cast(pos + up * (probeHeight * 0.5f), dir, wallProbeDistance, surfaceMask, transform, out var hit)) return false;
            if (climbWalls || Vector3.Angle(hit.normal, up) < 30f || Walkable(hit.normal)) return false;
            var slide = Vector3.ProjectOnPlane(vel, hit.normal);
            vel = slide - up * Vector3.Dot(slide, up);
            return true;
        }

        // gom pháp tuyến từ nhiều tia: dưới thân, phía trước, tường trước mặt, mép lồi
        bool ProbeSurface(Vector3 pos, Quaternion rot, out Vector3 point, out Vector3 normal)
        {
            var up = rot * Vector3.up;
            var forward = velocity.sqrMagnitude > 1e-4f ? velocity.normalized : rot * Vector3.forward;
            var right = Vector3.Cross(up, forward);
            var length = probeHeight + probeDepth;
            var sumNormal = Vector3.zero;
            var sumPoint = Vector3.zero;
            var weight = 0f;
            var centerHit = false;

            for (var i = 0; i < 5; i++)
            {
                var offset = i switch
                {
                    1 => forward * probeSpread,
                    2 => -forward * probeSpread,
                    3 => right * probeSpread,
                    4 => -right * probeSpread,
                    _ => Vector3.zero
                };
                if (!SurfaceProbe.Cast(pos + offset + up * probeHeight, -up, length, surfaceMask, transform, out var hit)) continue;
                if (!climbWalls && !Walkable(hit.normal)) continue;
                var w = i == 0 ? 2f : 1f;
                sumNormal += hit.normal * w;
                sumPoint += (hit.point - offset) * w;
                weight += w;
                if (i == 0) centerHit = true;
            }

            if (climbWalls)
            {
                if (SurfaceProbe.Cast(pos + up * (probeHeight * 0.5f), forward, wallProbeDistance, surfaceMask, transform, out var wall) &&
                    Vector3.Angle(wall.normal, up) > 30f)
                {
                    var closeness = 1f - wall.distance / wallProbeDistance;
                    var w = 1f + 4f * closeness;
                    sumNormal += wall.normal * w;
                    if (weight <= 0f)
                    {
                        sumPoint += wall.point * w;
                        weight += w;
                    }
                }

                if (!centerHit)
                {
                    var origin = pos + forward * probeSpread - up * probeDepth;
                    if (SurfaceProbe.Cast(origin, -forward, probeSpread * 3f, surfaceMask, transform, out var edge))
                    {
                        sumNormal += edge.normal * 3f;
                        if (weight <= 0f)
                        {
                            sumPoint = edge.point * 3f;
                            weight = 3f;
                        }
                    }
                }
            }

            if (weight <= 0f || sumNormal.sqrMagnitude < 1e-6f)
            {
                point = pos;
                normal = up;
                return false;
            }
            point = sumPoint / weight;
            normal = sumNormal.normalized;
            return true;
        }

        // mặt có đi bộ được khi không leo
        bool Walkable(Vector3 normal) => climbWalls || Vector3.Angle(normal, Vector3.up) <= maxWalkAngle;

        #endregion
    }
}
