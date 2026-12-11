using System;
using UnityEngine;
using Vtcong.Core;

namespace Vtcong.MultiLeg
{
    [DefaultExecutionOrder(100)]
    public class LegLocomotion : CustomBehaviour, ILateUpdateBehaviour
    {
        [SerializeField] Transform frame;
        [SerializeField] Transform body;
        [SerializeField] LegChain[] legs = Array.Empty<LegChain>();
        [SerializeField] LocomotionProfile profile;
        [SerializeField] LegPoseSource poseSource = LegPoseSource.BindPose;
        [SerializeField] bool procedural = true;
        [SerializeField, Range(0f, 1f)] float ikWeight = 1f;
        [SerializeField] LegGizmos gizmos = LegGizmos.All;
        [SerializeField, Range(0.5f, 2f), Tooltip("Dãn chân sang hai bên so với bind pose, áp dụng khi Initialize")] float stanceWidth = 1.4f;
        [SerializeField, Range(0.5f, 2f), Tooltip("Dãn chân theo chiều trước sau quanh giữa thân, > 1 khi các chân cùng bên đứng sát nhau; áp dụng khi Initialize")]
        float stanceLength = 1.5f;
        [SerializeField, Tooltip("Mũi chân trong bind pose cao hơn mặt đất dưới gốc thì hạ thân xuống cho chân chạm đất, áp dụng khi Initialize")]
        bool groundModel = true;
        [SerializeField, Tooltip("Điểm nghỉ của chân đi theo đốt thân chứa chân thay vì theo khung, áp dụng khi Initialize. Bật cho sâu, rết khi thân uốn theo SegmentTrail")]
        bool restOnSegment;
        [SerializeField, Tooltip("Cho chân bám tường đứng và mép lồi. Có SurfaceMotor thì theo SurfaceMotor.ClimbWalls")] bool climbWalls = true;

        Vector3 bodyBindPos;
        Transform capturedBody;
        float meanReach = 1f;
        Quaternion bodyBindRot;
        float bodyHeight, idleTime;
        Vector3 bodyUpLocal = Vector3.up;
        int[] order = Array.Empty<int>();
        SurfaceMotor motor;
        Vector3 lastFramePos, lastFrameForward, frameVelocity;
        float yawRate, groundBase, groundOffset, bottomOffset;
        float gaitClock, gaitPeriod = 1f;
        int gaitGroups = 2;
        bool hasGroundBase, started;

        const float MaxTurnLead = 40f;
        const float FoldRatio = 0.65f;
        const float UrgentError = 0.6f;
        const float LiftHeight = 0.35f;
        const float Cadence = 0.8f;
        const float MinFootGap = 0.2f;
        const float MaxPlaceSpan = 0.9f;

        public LegChain[] Legs => legs;
        public Transform Frame => frame ? frame : transform;
        public Transform Body => body;
        public LocomotionProfile Profile => profile ? profile : LocomotionProfile.Fallback;
        public LocomotionProfile ProfileAsset => profile;
        public LegPoseSource PoseSource { get => poseSource; set => poseSource = value; }
        public float IKWeight => ikWeight;
        public LegGizmos Gizmos => gizmos;
        public bool Procedural { get => procedural; set => procedural = value; }
        public float StanceWidth { get => stanceWidth; set => stanceWidth = Mathf.Clamp(value, 0.5f, 2f); }
        public float StanceLength { get => stanceLength; set => stanceLength = Mathf.Clamp(value, 0.5f, 2f); }
        public bool RestOnSegment { get => restOnSegment; set => restOnSegment = value; }
        public bool IsInitialized { get; private set; }
        public bool IsMoving { get; private set; }
        public int SteppingCount { get; private set; }
        public float BodyHeightOffset => bodyHeight;
        public Vector2 BodyLean { get; set; }
        public bool IsAirborne { get; private set; }
        public bool ForceAirborne { get; set; }
        public bool ClimbWalls
        {
            get => Climbing;
            set
            {
                climbWalls = value;
                if (motor) motor.ClimbWalls = value;
            }
        }
        bool Climbing => motor ? motor.ClimbWalls : climbWalls;

        #region Lifecycle

        // gán khung, thân, danh sách chân và profile bằng code
        public void Configure(Transform frameTransform, LegChain[] legChains, Transform bodyTransform = null, LocomotionProfile locomotionProfile = null,
            LegPoseSource source = LegPoseSource.BindPose)
        {
            frame = frameTransform;
            legs = legChains ?? Array.Empty<LegChain>();
            body = bodyTransform;
            profile = locomotionProfile;
            poseSource = source;
            IsInitialized = false;
        }

        // đo bind pose, tính hàng xóm, đặt chân về trạng thái đứng
        public void Initialize()
        {
            IsInitialized = false;
            if (legs == null || legs.Length == 0)
            {
                Debug.LogError($"[MultiLeg] {name}: LegLocomotion has no legs; detect them with LegRigDetector and call Configure first.", this);
                enabled = false;
                return;
            }

            if (!body) body = FindBody();
            if (body && body == capturedBody) RestoreBody();
            var f = Frame;
            var valid = 0;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.Initialize(f, stanceWidth))
                {
                    Debug.LogWarning($"[MultiLeg] {name}: leg {i} ({leg?.name}) is missing upper or tip bone and is skipped.", this);
                    continue;
                }
                valid++;
            }

            if (valid == 0)
            {
                Debug.LogError($"[MultiLeg] {name}: no valid legs.", this);
                enabled = false;
                return;
            }

            if (body && body != capturedBody)
            {
                capturedBody = body;
                bodyBindPos = body.localPosition;
                bodyBindRot = body.localRotation;
            }
            meanReach = 0f;
            for (var i = 0; i < legs.Length; i++)
                if (legs[i] != null && legs[i].IsInitialized) meanReach += legs[i].Reach / valid;
            bottomOffset = Vector3.Dot(f.position - FrameBottom(f), f.up);
            StretchStance(f, valid);
            GroundModel(f, valid);
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                leg.restSpan = Vector3.Distance(f.TransformPoint(leg.restLocal), leg.upper.position - f.up * groundOffset) / leg.Reach;
                leg.restSpace = restOnSegment ? (leg.hip ? leg.hip.parent : leg.upper.parent) : null;
                if (leg.restSpace == f) leg.restSpace = null;
                if (leg.restSpace) leg.restSpaceLocal = leg.restSpace.InverseTransformPoint(f.TransformPoint(leg.restLocal));
            }
            f.TryGetComponent(out motor);
            bodyHeight = 0f;
            bodyUpLocal = Vector3.up;
            idleTime = 0f;
            order = new int[legs.Length];
            BuildNeighbors();
            AssignPhases();
            ResetFrameMotion();
            IsInitialized = true;
        }

        // pha của từng chân trong chu kỳ nhịp bước, xếp theo bên trái phải và thứ tự trước sau
        void AssignPhases()
        {
            var gait = Profile.Gait;
            var most = 1;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                int rank = 0, count = 1;
                for (var j = 0; j < legs.Length; j++)
                {
                    var other = legs[j];
                    if (j == i || other == null || !other.IsInitialized || other.restLocal.x < 0f != leg.restLocal.x < 0f) continue;
                    count++;
                    if (other.restLocal.z > leg.restLocal.z) rank++;
                }
                most = Mathf.Max(most, count);
                var side = leg.restLocal.x < 0f ? 0 : 1;
                leg.phase = gait == GaitMode.Wave ? Mathf.Repeat((count - 1 - rank) / (float)count + side * 0.5f, 1f) : (rank + side) % 2 * 0.5f;
                if (leg.gaitPhase >= 0f) leg.phase = Mathf.Repeat(leg.gaitPhase, 1f);
            }
            gaitGroups = gait == GaitMode.Wave ? Mathf.Max(2, most) : 2;
            gaitClock = 0f;
            for (var i = 0; i < legs.Length; i++)
                if (legs[i] != null && legs[i].IsInitialized) legs[i].lastCycle = Mathf.FloorToInt(-legs[i].phase);
        }

        // đồng hồ nhịp bước chạy theo tốc độ: mỗi chu kỳ thân đi được khoảng ngưỡng bước, để mỗi chân tới lượt trước khi lệch quá xa; báo chân nào vừa tới lượt nhấc
        void AdvanceGait(float dt)
        {
            var stride = meanReach * Profile.StepThreshold * 1.4f;
            gaitPeriod = Mathf.Clamp(stride / Mathf.Max(frameVelocity.magnitude, 1e-3f), gaitGroups * 0.06f, gaitGroups * Profile.StepDuration * 2f);
            gaitClock += dt / gaitPeriod;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                var cycle = Mathf.FloorToInt(gaitClock - leg.phase);
                leg.gaitWindow = cycle > leg.lastCycle;
                leg.lastCycle = cycle;
            }
        }

        bool UseGait => Profile.Gait != GaitMode.Free && IsMoving;

        // mũi chân trong bind pose lơ lửng trên mặt đất dưới khung thì hạ thân xuống bấy nhiêu, điểm nghỉ nằm trên mặt đất
        void GroundModel(Transform f, int valid)
        {
            groundOffset = 0f;
            if (!groundModel || !body) return;
            var up = f.up;
            var mean = Vector3.zero;
            for (var i = 0; i < legs.Length; i++)
                if (legs[i] != null && legs[i].IsInitialized) mean += f.TransformPoint(legs[i].restLocal) / valid;
            var lift = Mathf.Min(Vector3.Dot(mean - FrameBottom(f), up), meanReach * 0.8f);
            if (lift < meanReach * 0.05f) return;
            groundOffset = lift;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized || leg.overrideRest) continue;
                leg.lastRest = f.TransformPoint(leg.restLocal) - up * lift;
                leg.restLocal = f.InverseTransformPoint(leg.lastRest);
            }
        }

        // mặt đất mà khung đứng lên: đáy collider của khung nếu có, không thì gốc khung; không bắn tia để khỏi sai khi sinh ra lơ lửng
        static Vector3 FrameBottom(Transform f)
        {
            var up = f.up;
            if (f.TryGetComponent(out CharacterController cc))
                return f.TransformPoint(cc.center) - up * (cc.height * 0.5f * f.lossyScale.y);
            if (f.TryGetComponent(out CapsuleCollider cap) && !cap.isTrigger)
            {
                var half = cap.direction == 1 ? cap.height * 0.5f : cap.radius;
                return f.TransformPoint(cap.center) - up * (half * f.lossyScale.y);
            }
            if (f.TryGetComponent(out SphereCollider sphere) && !sphere.isTrigger)
                return f.TransformPoint(sphere.center) - up * (sphere.radius * f.lossyScale.y);
            if (f.TryGetComponent(out BoxCollider box) && !box.isTrigger)
                return f.TransformPoint(box.center) - up * (box.size.y * 0.5f * f.lossyScale.y);
            return f.position;
        }

        // giữ khoảng cách trước sau tối thiểu với chân kề cùng bên, để các chân không chụm vào nhau
        Vector3 Separate(LegChain leg, Vector3 point, Vector3 forward)
        {
            var gap = leg.Reach * MinFootGap;
            if (leg.frontLeg >= 0)
            {
                var d = Vector3.Dot(FootOrTarget(legs[leg.frontLeg]) - point, forward);
                if (d < gap) point -= forward * (gap - d);
            }
            if (leg.backLeg >= 0)
            {
                var d = Vector3.Dot(point - FootOrTarget(legs[leg.backLeg]), forward);
                if (d < gap) point += forward * (gap - d);
            }
            return point;
        }

        // chỗ bàn chân sẽ đứng: đích nếu đang bước, vị trí hiện tại nếu đang chạm đất
        static Vector3 FootOrTarget(LegChain leg) => leg.State == LegState.Stepping ? leg.desired : leg.FootPosition;

        // dãn điểm nghỉ theo chiều trước sau quanh tâm các háng, giữ nguyên độ dang ngang; quá tầm với thì dãn ít hơn
        void StretchStance(Transform f, int valid)
        {
            if (Mathf.Approximately(stanceLength, 1f)) return;
            var center = 0f;
            for (var i = 0; i < legs.Length; i++)
                if (legs[i] != null && legs[i].IsInitialized) center += f.InverseTransformPoint(legs[i].upper.position).z / valid;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized || leg.overrideRest) continue;
                var hip = f.InverseTransformPoint(leg.upper.position);
                var local = leg.restLocal;
                var bindZ = local.z - hip.z;
                local.z = center + (local.z - center) * stanceLength;
                var d = local - hip;
                var limit = leg.Reach * 0.82f;
                var room = Mathf.Sqrt(Mathf.Max(0f, limit * limit - d.y * d.y - d.x * d.x));
                var maxZ = Mathf.Max(room, Mathf.Abs(bindZ));
                d.z = Mathf.Clamp(d.z, -maxZ, maxZ);
                leg.restLocal = hip + d;
                leg.lastRest = f.TransformPoint(leg.restLocal);
            }
        }

        // điểm nghỉ của chân trong thế giới: theo đốt thân chứa chân khi bật restOnSegment, không thì theo khung
        static Vector3 RestPoint(LegChain leg, Transform f) => leg.restSpace ? leg.restSpace.TransformPoint(leg.restSpaceLocal) : f.TransformPoint(leg.restLocal);

        // xoá vận tốc và tốc độ quay đã đo của khung, dùng khi khởi tạo hoặc dịch chuyển tức thời
        void ResetFrameMotion()
        {
            var f = Frame;
            lastFramePos = f.position;
            lastFrameForward = f.forward;
            frameVelocity = Vector3.zero;
            yawRate = 0f;
            hasGroundBase = false;
        }

        // đổi trọng số IK chung
        public void SetIKWeight(float weight) => ikWeight = Mathf.Clamp01(weight);

        // đặt mọi chân xuống ngay điểm đứng, dùng sau khi dịch chuyển tức thời
        public void SnapFeet()
        {
            if (!IsInitialized) return;
            var f = Frame;
            ResetFrameMotion();
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                var rest = RestPoint(leg, f);
                leg.lastRest = rest;
                leg.restVelocity = Vector3.zero;
                Probe(leg, rest, f.up);
                leg.FootPosition = leg.desired;
                leg.FootNormal = leg.desiredNormal;
                leg.State = leg.hasGround ? LegState.Grounded : LegState.Airborne;
                leg.hanging = false;
            }
        }

        // khởi tạo lần đầu khi vào play mode
        protected override void OnBehaviourStart()
        {
            started = true;
            if (!IsInitialized) Initialize();
        }

        // bật lại sau khi tắt (đổi dạng): đo lại từ bind pose
        protected override void OnBehaviourEnable()
        {
            if (started && !IsInitialized) Initialize();
        }

        // tắt (đổi dạng): trả chân và thân về bind pose, lần bật sau khởi tạo lại
        protected override void OnBehaviourDisable()
        {
            if (!IsInitialized) return;
            for (var i = 0; i < legs.Length; i++)
                if (legs[i] != null) legs[i].RestoreBindPose();
            if (body && body == capturedBody) RestoreBody();
            IsInitialized = false;
        }

        // cập nhật bước chân, thân rồi giải IK sau animation
        public void OnBehaviourLateUpdate(float dt)
        {
            if (!IsInitialized) return;
            if (!procedural)
            {
                GroundFeet(dt);
                SolveLegs();
                return;
            }
            if (dt > 0f)
            {
                UpdateDesired(dt);
                if (UseGait) AdvanceGait(dt);
                ScheduleSteps(dt);
                AdvanceSteps(dt);
            }
            if (body && Profile.AdaptBody) AdaptBody(dt);
            SolveLegs();
        }

        // chế độ chỉ đặt chân (Procedural tắt): Animator lo dáng đi, mỗi bàn chân được nâng hạ theo độ cao mặt đất dưới nó
        // so với mặt phẳng khung, thân hạ xuống cho chân ở chỗ thấp nhất còn với tới
        void GroundFeet(float dt)
        {
            var f = Frame;
            var up = f.up;
            var p = Profile;
            var bottom = f.position - up * bottomOffset;
            var k = dt > 0f ? 1f - Mathf.Exp(-p.BodySmoothing * dt) : 1f;
            if (poseSource == LegPoseSource.BindPose && body && body == capturedBody) RestoreBody();
            var lowest = 0f;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                if (poseSource == LegPoseSource.BindPose) leg.RestoreBindPose();
                var tip = leg.tip.position;
                var above = leg.Reach * p.RayAbove;
                var lift = 0f;
                var normal = up;
                var grounded = false;
                if (!ForceAirborne && SurfaceProbe.Cast(tip + up * above, -up, above + leg.Reach * p.RayBelow, p.GroundMask, f, out var hit))
                {
                    lift = Mathf.Clamp(Vector3.Dot(hit.point - bottom, up), -leg.Reach * 0.5f, leg.Reach * 0.5f);
                    normal = hit.normal;
                    grounded = true;
                }
                leg.groundLift = Mathf.Lerp(leg.groundLift, lift, k);
                leg.hasGround = grounded;
                lowest = Mathf.Min(lowest, leg.groundLift);
                leg.FootPosition = tip + up * leg.groundLift;
                leg.FootNormal = normal;
                leg.State = LegState.Grounded;
            }
            IsAirborne = ForceAirborne;
            if (!body || !p.AdaptBody) return;
            bodyHeight = Mathf.Lerp(bodyHeight, lowest, k);
            body.position += up * bodyHeight;
        }

        #endregion

        #region Stepping

        // tính điểm đặt chân mong muốn: điểm nghỉ đón trước theo vận tốc và góc quay của khung, rồi dò mặt đất
        void UpdateDesired(float dt)
        {
            var f = Frame;
            var up = f.up;
            var p = Profile;
            var moving = false;
            var k = 1f - Mathf.Exp(-12f * dt);
            TrackFrame(f, up, dt, k);
            var leadTime = p.StepDuration * p.StepLead;
            var depth = float.MaxValue;
            var turn = Quaternion.AngleAxis(Mathf.Clamp(yawRate * leadTime, -MaxTurnLead, MaxTurnLead), up);
            var center = f.position;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                var rest = RestPoint(leg, f);
                var delta = rest - leg.lastRest;
                leg.lastRest = rest;
                var velocity = delta.sqrMagnitude > leg.Reach * leg.Reach * 4f ? Vector3.zero : delta / dt;
                leg.restVelocity = Vector3.Lerp(leg.restVelocity, velocity, k);
                if (velocity.sqrMagnitude > leg.Reach * leg.Reach * 0.0025f) moving = true;
                var shift = frameVelocity * leadTime;
                var maxLead = leg.Reach * p.MaxLead;
                if (shift.sqrMagnitude > maxLead * maxLead) shift = shift.normalized * maxLead;
                Probe(leg, KeepInReach(leg, Separate(leg, center + turn * (rest - center) + shift, f.forward), up), up);
                if (leg.hasGround) depth = Mathf.Min(depth, Vector3.Dot(rest - leg.desired, up));
            }
            IsAirborne = ForceAirborne || Lifted(depth, dt);
            IsMoving = moving;
            idleTime = moving ? 0f : idleTime + dt;
        }

        // thân đang bay khi mặt đất dưới các điểm đứng xa hơn hẳn độ cao quen thuộc lúc đứng; độ cao đó tự học khi chạm đất
        bool Lifted(float depth, float dt)
        {
            if (depth == float.MaxValue) return true;
            if (!hasGroundBase)
            {
                groundBase = groundModel ? 0f : Mathf.Max(depth, -meanReach * 0.1f);
                hasGroundBase = true;
            }
            if (depth > groundBase + meanReach * LiftHeight) return true;
            groundBase = Mathf.Max(Mathf.Lerp(groundBase, depth, 1f - Mathf.Exp(-2f * dt)), -meanReach * 0.1f);
            return false;
        }

        // đo vận tốc ngang và tốc độ quay quanh trục lên của khung, bỏ qua bước nhảy do dịch chuyển tức thời
        void TrackFrame(Transform f, Vector3 up, float dt, float k)
        {
            var pos = f.position;
            var forward = f.forward;
            var delta = Vector3.ProjectOnPlane(pos - lastFramePos, up);
            var angle = Vector3.SignedAngle(lastFrameForward, forward, up);
            var jump = delta.sqrMagnitude > meanReach * meanReach * 4f || Mathf.Abs(angle) > 90f;
            var stopped = delta.sqrMagnitude < meanReach * meanReach * 1e-6f;
            frameVelocity = Vector3.Lerp(frameVelocity, jump ? Vector3.zero : delta / dt, stopped ? 1f - Mathf.Exp(-30f * dt) : k);
            yawRate = Mathf.Lerp(yawRate, jump ? 0f : angle / dt, k);
            lastFramePos = pos;
            lastFrameForward = forward;
        }

        // kéo điểm dự đoán về trong tầm với của gốc chân theo phương ngang, tránh đặt chân quá xa khi xoay gắt
        static Vector3 KeepInReach(LegChain leg, Vector3 point, Vector3 up)
        {
            var root = leg.upper.position;
            var limit = leg.Reach * (leg.SingleJoint ? 1f : 0.88f);
            var offset = point - root;
            if (offset.sqrMagnitude <= limit * limit) return point;
            var vertical = Vector3.Dot(offset, up);
            var flat = offset - up * vertical;
            var flatLength = flat.magnitude;
            if (Mathf.Abs(vertical) >= limit || flatLength < 1e-5f) return point;
            return root + up * vertical + flat * (Mathf.Sqrt(limit * limit - vertical * vertical) / flatLength);
        }

        // dò điểm đặt chân: mặt dưới điểm dự đoán phải với tới, không bị vật che, không quá dốc;
        // mặt đó thấp hơn hẳn mặt đang đứng (mép bậc) thì ưu tiên giữ chân trên mặt đang đứng, kéo điểm về phía thân;
        // đang leo thì cho bám cả tường trước mặt và mặt bên kia mép lồi
        void Probe(LegChain leg, Vector3 point, Vector3 up)
        {
            var p = Profile;
            if (FootHit(leg, point, up, out var hit))
            {
                if (Drop(hit.point, up) > leg.Reach * p.EdgeDrop && InwardHit(leg, point, up, out var near)) hit = near;
                SetDesired(leg, hit);
                return;
            }
            if (InwardHit(leg, point, up, out hit) || InwardHit(leg, point, up, out hit, false))
            {
                SetDesired(leg, hit);
                return;
            }
            if (Climbing && ClimbHit(leg, point, up, out hit))
            {
                SetDesired(leg, hit);
                return;
            }
            leg.desired = point - up * (leg.Reach * 0.15f);
            leg.desiredNormal = up;
            leg.hasGround = false;
        }

        // đang leo: bám tường trước mặt hoặc mặt bên kia mép lồi, chỉ nhận chỗ trong tầm với
        bool ClimbHit(LegChain leg, Vector3 point, Vector3 up, out RaycastHit hit)
        {
            var p = Profile;
            var self = Frame;
            var hip = leg.upper.position;
            var limit = PlaceSpan(leg);
            var toBody = self.position - point;
            if (SurfaceProbe.Cast(hip, point - hip, leg.Reach * 1.1f, p.GroundMask, self, out hit) && (hit.point - hip).sqrMagnitude <= limit * limit) return true;
            if (SurfaceProbe.Cast(point, toBody, toBody.magnitude, p.GroundMask, self, out hit) && (hit.point - hip).sqrMagnitude <= limit * limit) return true;
            var below = point - up * (leg.Reach * 0.5f);
            return SurfaceProbe.Cast(below, toBody, toBody.magnitude, p.GroundMask, self, out hit) && (hit.point - hip).sqrMagnitude <= limit * limit;
        }

        // tia thẳng xuống tại điểm dự đoán, chỉ nhận mặt chân đặt được
        bool FootHit(LegChain leg, Vector3 point, Vector3 up, out RaycastHit hit)
        {
            var p = Profile;
            var above = leg.Reach * p.RayAbove;
            return SurfaceProbe.Cast(point + up * above, -up, above + leg.Reach * p.RayBelow, p.GroundMask, Frame, out hit) && Usable(leg, hit, up);
        }

        // kéo dần điểm dự đoán về phía háng, lấy mặt đầu tiên đặt được và không thấp hơn hẳn mặt đang đứng
        bool InwardHit(LegChain leg, Vector3 point, Vector3 up, out RaycastHit hit, bool limitDrop = true)
        {
            var hip = leg.upper.position;
            var anchor = hip - up * Vector3.Dot(hip - point, up);
            var limit = leg.Reach * Profile.EdgeDrop;
            for (var i = 1; i <= 3; i++)
                if (FootHit(leg, Vector3.Lerp(point, anchor, i * 0.2f), up, out hit) && (!limitDrop || Drop(hit.point, up) <= limit)) return true;
            hit = default;
            return false;
        }

        // mặt đặt được: không dốc quá giới hạn (trừ khi leo), trong tầm với, không bị tường che giữa háng và điểm đặt
        bool Usable(LegChain leg, RaycastHit hit, Vector3 up)
        {
            if (!Climbing && Vector3.Angle(hit.normal, up) > Profile.MaxFootSlope) return false;
            var hip = leg.upper.position;
            var limit = PlaceSpan(leg);
            if ((hit.point - hip).sqrMagnitude > limit * limit) return false;
            var height = Mathf.Max(Vector3.Dot(hip - hit.point, up), leg.Reach * 0.2f);
            var over = hit.point + up * height - hip;
            return !SurfaceProbe.Cast(hip, over, over.magnitude, Profile.GroundMask, Frame, out _);
        }

        // độ sâu của điểm so với mặt phẳng khung đang đứng
        float Drop(Vector3 point, Vector3 up) => Vector3.Dot(Frame.position - point, up) - bottomOffset;

        // ghi điểm đặt chân mong muốn từ kết quả dò
        static void SetDesired(LegChain leg, RaycastHit hit)
        {
            leg.desired = hit.point;
            leg.desiredNormal = hit.normal;
            leg.hasGround = true;
        }

        // chọn chân cần bước theo sai lệch, không cho hai chân kề nhau cùng bước
        void ScheduleSteps(float dt)
        {
            var p = Profile;
            if (IsAirborne)
            {
                HangLegs(dt);
                return;
            }
            var maxStepping = Mathf.Max(1, Mathf.RoundToInt(legs.Length * p.MaxSteppingRatio));
            var stepping = 0;
            var count = 0;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                if (leg.State == LegState.Stepping) stepping++;
                else
                {
                    if (leg.State == LegState.Airborne) Hang(leg, leg.desired, dt);
                    order[count++] = i;
                }
            }

            for (var a = 1; a < count; a++)
            {
                var key = order[a];
                var e = StepPriority(legs[key]);
                var b = a - 1;
                while (b >= 0 && StepPriority(legs[order[b]]) < e)
                {
                    order[b + 1] = order[b];
                    b--;
                }
                order[b + 1] = key;
            }

            var settle = idleTime >= p.IdleSettleDelay;
            var gait = UseGait;
            for (var c = 0; c < count; c++)
            {
                var index = order[c];
                var leg = legs[index];
                var error = StepError(leg);
                var span = (leg.FootPosition - leg.upper.position).sqrMagnitude / (leg.Reach * leg.Reach);
                var minSpan = MinSpan(leg);
                var outOfRange = (span > MaxSpan(leg) || span < minSpan * minSpan) && error > leg.Reach * 0.05f;
                var critical = leg.State == LegState.Airborne || outOfRange;
                var urgent = critical || error > leg.Reach * UrgentError;
                if (stepping >= maxStepping && !urgent) continue;
                var due = gait ? leg.gaitWindow && error > leg.Reach * p.IdleSettleThreshold || urgent
                    : error > leg.Reach * p.StepThreshold || (settle && error > leg.Reach * p.IdleSettleThreshold);
                var need = leg.State == LegState.Airborne ? leg.hasGround : !leg.hasGround || outOfRange || due;
                if (!need) continue;
                if (error > leg.Reach * 3f)
                {
                    leg.FootPosition = leg.desired;
                    leg.FootNormal = leg.desiredNormal;
                    leg.hanging = false;
                    if (leg.hasGround) leg.State = LegState.Grounded;
                    continue;
                }
                if (!(gait && leg.gaitWindow) && NeighborStepping(leg) && !critical) continue;
                if (!leg.hasGround)
                {
                    leg.State = LegState.Airborne;
                    continue;
                }
                leg.State = LegState.Stepping;
                leg.hanging = false;
                leg.stepFrom = leg.FootPosition;
                leg.stepT = 0f;
                stepping++;
            }
            SteppingCount = stepping;
        }

        // thân đang bay: mọi chân nhấc lên, co về dưới điểm nghỉ và đi theo thân
        void HangLegs(float dt)
        {
            var f = Frame;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                leg.State = LegState.Airborne;
                Hang(leg, RestPoint(leg, f) + f.up * (leg.Reach * 0.15f), dt);
            }
            SteppingCount = 0;
        }

        // kéo bàn chân đang nhấc về đích trong toạ độ của khung, để chân bám theo thân khi chạy nhanh
        void Hang(LegChain leg, Vector3 target, float dt)
        {
            var f = Frame;
            if (!leg.hanging)
            {
                leg.hangLocal = f.InverseTransformPoint(leg.FootPosition);
                leg.hanging = true;
            }
            leg.hangLocal = Vector3.Lerp(leg.hangLocal, f.InverseTransformPoint(target), 1f - Mathf.Exp(-12f * dt));
            leg.FootPosition = f.TransformPoint(leg.hangLocal);
            leg.FootNormal = f.up;
        }

        // di chuyển chân đang bước theo cung về điểm mong muốn
        void AdvanceSteps(float dt)
        {
            var p = Profile;
            var up = Frame.up;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized || leg.State != LegState.Stepping) continue;
                var speed = leg.restVelocity.magnitude / Mathf.Max(0.01f, leg.Reach);
                var rate = Mathf.Max((1f + speed * 0.25f) / p.StepDuration, speed / Mathf.Max(0.05f, p.StepThreshold * Cadence));
                if (idleTime >= p.IdleSettleDelay) rate *= p.IdleSettleSpeed;
                else if (UseGait) rate = Mathf.Max(rate, gaitGroups / gaitPeriod);
                leg.stepT = Mathf.Min(1f, leg.stepT + dt * rate);
                var t = leg.stepT;
                var s = Mathf.Lerp(t * t * (3f - 2f * t), t * (2f - t), Mathf.Clamp01(speed / 6f));
                var lift = Mathf.Sin(t * Mathf.PI) * leg.Reach * p.StepHeight;
                leg.FootPosition = Vector3.Lerp(leg.stepFrom, leg.desired, s) + up * lift;
                leg.FootNormal = Vector3.Slerp(leg.FootNormal, leg.desiredNormal, s);
                if (t < 1f) continue;
                leg.FootPosition = leg.desired;
                leg.FootNormal = leg.desiredNormal;
                leg.State = leg.hasGround ? LegState.Grounded : LegState.Airborne;
            }
        }

        // khoảng cách từ chân hiện tại tới điểm mong muốn
        static float StepError(LegChain leg) => Vector3.Distance(leg.FootPosition, leg.desired);

        // thứ tự ưu tiên bước: chân gần hết tầm với hoặc bị gập sát thân lên trước, sau đó theo độ lệch
        static float StepPriority(LegChain leg)
        {
            var span = (leg.FootPosition - leg.upper.position).sqrMagnitude / (leg.Reach * leg.Reach);
            var minSpan = MinSpan(leg);
            return StepError(leg) + (span > MaxSpan(leg) || span < minSpan * minSpan ? leg.Reach * 10f : 0f);
        }

        // bình phương độ duỗi (theo tầm với) coi là quá tầm; chân 1 khớp không co duỗi được nên nới rộng, chân đứng gần thẳng thì không thấp hơn tư thế đứng
        static float MaxSpan(LegChain leg) => leg.SingleJoint ? 1.69f : Mathf.Max(0.88f, (leg.restSpan + 0.05f) * (leg.restSpan + 0.05f));

        // xa nhất từ háng tới điểm đặt chân được nhận; chân 1 khớp chỉ chĩa về điểm đặt nên nhận xa hơn tầm với; luôn nhận được tư thế đứng
        static float PlaceSpan(LegChain leg) => leg.Reach * (leg.SingleJoint ? 1.3f : Mathf.Max(MaxPlaceSpan, leg.restSpan + 0.05f));

        // khoảng cách tối thiểu từ háng tới bàn chân (theo tầm với) trước khi coi là gập sát thân
        static float MinSpan(LegChain leg) => Mathf.Max(0.3f, leg.MinReach * 1.15f / leg.Reach, leg.restSpan * FoldRatio);

        // có chân hàng xóm nào đang bước không
        bool NeighborStepping(LegChain leg)
        {
            var n = leg.neighbors;
            for (var i = 0; i < n.Length; i++)
            {
                var j = n[i];
                if (j >= 0 && j < legs.Length && legs[j] != null && legs[j].State == LegState.Stepping) return true;
            }
            return false;
        }

        // tự tính hàng xóm: chân trước, sau cùng bên và chân đối diện gần nhất
        void BuildNeighbors()
        {
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                int front = -1, back = -1, across = -1;
                float frontD = float.MaxValue, backD = float.MaxValue, acrossD = float.MaxValue;
                var r = leg.restLocal;
                for (var j = 0; j < legs.Length; j++)
                {
                    var other = legs[j];
                    if (j == i || other == null || !other.IsInitialized) continue;
                    var o = other.restLocal;
                    var dz = o.z - r.z;
                    if (Mathf.Sign(o.x) != Mathf.Sign(r.x))
                    {
                        if (Mathf.Abs(dz) < acrossD)
                        {
                            acrossD = Mathf.Abs(dz);
                            across = j;
                        }
                    }
                    else if (dz > 0f && dz < frontD)
                    {
                        frontD = dz;
                        front = j;
                    }
                    else if (dz <= 0f && -dz < backD)
                    {
                        backD = -dz;
                        back = j;
                    }
                }
                leg.frontLeg = front;
                leg.backLeg = back;
                if (leg.neighbors != null && leg.neighbors.Length > 0) continue;
                var n = 0;
                var list = new int[3];
                if (front >= 0) list[n++] = front;
                if (back >= 0) list[n++] = back;
                if (across >= 0) list[n++] = across;
                Array.Resize(ref list, n);
                leg.neighbors = list;
            }
        }

        #endregion

        #region Body

        // nâng hạ và nghiêng thân theo mặt phẳng chân đang chạm
        void AdaptBody(float dt)
        {
            var p = Profile;
            var f = Frame;
            var up = f.up;
            float sumH = 0f, sumX = 0f, sumZ = 0f, n = 0f;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized || leg.State == LegState.Airborne) continue;
                var target = leg.State == LegState.Stepping ? leg.desired : leg.FootPosition;
                sumH += Vector3.Dot(target - f.TransformPoint(leg.restLocal), up);
                sumX += leg.restLocal.x;
                sumZ += leg.restLocal.z;
                n++;
            }

            var targetHeight = 0f;
            var targetUp = Vector3.up;
            if (n > 0f)
            {
                var meanH = sumH / n;
                var meanX = sumX / n;
                var meanZ = sumZ / n;
                float sxh = 0f, sxx = 0f, szh = 0f, szz = 0f;
                for (var i = 0; i < legs.Length; i++)
                {
                    var leg = legs[i];
                    if (leg == null || !leg.IsInitialized || leg.State == LegState.Airborne) continue;
                    var target = leg.State == LegState.Stepping ? leg.desired : leg.FootPosition;
                    var h = Vector3.Dot(target - f.TransformPoint(leg.restLocal), up) - meanH;
                    var x = leg.restLocal.x - meanX;
                    var z = leg.restLocal.z - meanZ;
                    sxh += x * h;
                    sxx += x * x;
                    szh += z * h;
                    szz += z * z;
                }
                var slopeX = sxx > 1e-5f ? sxh / sxx * p.BodyTiltFollow : 0f;
                var slopeZ = szz > 1e-5f ? szh / szz * p.BodyTiltFollow : 0f;
                targetUp = Vector3.RotateTowards(Vector3.up, new Vector3(-slopeX, 1f, -slopeZ).normalized, p.MaxBodyTilt * Mathf.Deg2Rad, 0f);
                targetHeight = Mathf.Clamp(meanH * p.BodyHeightFollow, -meanReach * 0.6f, meanReach * 0.6f);
            }

            var lean = BodyLean;
            if (lean.sqrMagnitude > 1e-4f) targetUp = Quaternion.Euler(lean.y, 0f, -lean.x) * targetUp;

            var k = 1f - Mathf.Exp(-p.BodySmoothing * dt);
            bodyHeight = Mathf.Lerp(bodyHeight, targetHeight, k);
            bodyUpLocal = Vector3.Slerp(bodyUpLocal, targetUp, k);

            var parent = body.parent;
            var parentRot = parent ? parent.rotation : Quaternion.identity;
            var basePos = parent ? parent.TransformPoint(bodyBindPos) : bodyBindPos;
            var tilt = Quaternion.FromToRotation(up, f.rotation * bodyUpLocal);
            body.SetPositionAndRotation(basePos + up * (bodyHeight - groundOffset), tilt * parentRot * bodyBindRot);
        }

        // trả thân về bind pose trước khi đo
        void RestoreBody()
        {
            body.localPosition = bodyBindPos;
            body.localRotation = bodyBindRot;
        }

        // lấy cha chung của gốc các chân làm thân
        Transform FindBody()
        {
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null) continue;
                var root = leg.hip ? leg.hip : leg.upper;
                if (root && root.parent && root.parent != Frame) return root.parent;
            }
            return null;
        }

        #endregion

        #region Solve

        // giải IK cho từng chân về vị trí bàn chân hiện tại
        void SolveLegs()
        {
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                if (poseSource == LegPoseSource.BindPose) leg.RestoreBindPose();
                var target = leg.targetOverride ? leg.targetOverride.position : leg.FootPosition;
                leg.Target = target;
                leg.Solve(target, ikWeight * leg.Weight);
            }
        }

        #endregion
    }
}
