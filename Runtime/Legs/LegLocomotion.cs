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
        [SerializeField, Range(0.5f, 2f), Tooltip("Dãn chân sang hai bên so với bind pose, áp dụng khi Initialize")] float stanceWidth = 1f;

        Vector3 bodyBindPos;
        Transform capturedBody;
        float meanReach = 1f;
        Quaternion bodyBindRot;
        float bodyHeight, idleTime;
        Vector3 bodyUpLocal = Vector3.up;
        int[] order = Array.Empty<int>();
        SurfaceMotor motor;
        Vector3 lastFramePos, lastFrameForward, frameVelocity;
        float yawRate;

        const float MaxTurnLead = 40f;
        const float FoldRatio = 0.65f;
        const float UrgentError = 0.6f;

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
        public bool IsInitialized { get; private set; }
        public bool IsMoving { get; private set; }
        public int SteppingCount { get; private set; }
        public float BodyHeightOffset => bodyHeight;
        public Vector2 BodyLean { get; set; }
        bool Climbing => motor && motor.ClimbWalls;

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
                    Debug.LogWarning($"[MultiLeg] {name}: leg {i} ({leg?.name}) is missing upper, lower or tip bone and is skipped.", this);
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
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                meanReach += leg.Reach / valid;
                leg.restSpan = Vector3.Distance(f.TransformPoint(leg.restLocal), leg.upper.position) / leg.Reach;
            }
            f.TryGetComponent(out motor);
            bodyHeight = 0f;
            bodyUpLocal = Vector3.up;
            idleTime = 0f;
            order = new int[legs.Length];
            BuildNeighbors();
            ResetFrameMotion();
            IsInitialized = true;
        }

        // xoá vận tốc và tốc độ quay đã đo của khung, dùng khi khởi tạo hoặc dịch chuyển tức thời
        void ResetFrameMotion()
        {
            var f = Frame;
            lastFramePos = f.position;
            lastFrameForward = f.forward;
            frameVelocity = Vector3.zero;
            yawRate = 0f;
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
                var rest = f.TransformPoint(leg.restLocal);
                leg.lastRest = rest;
                leg.restVelocity = Vector3.zero;
                Probe(leg, rest, f.up);
                leg.FootPosition = leg.desired;
                leg.FootNormal = leg.desiredNormal;
                leg.State = leg.hasGround ? LegState.Grounded : LegState.Airborne;
            }
        }

        // khởi tạo lần đầu khi vào play mode
        protected override void OnBehaviourStart()
        {
            if (!IsInitialized) Initialize();
        }

        // cập nhật bước chân, thân rồi giải IK sau animation
        public void OnBehaviourLateUpdate(float dt)
        {
            if (!IsInitialized) return;
            if (procedural && dt > 0f)
            {
                UpdateDesired(dt);
                ScheduleSteps(dt);
                AdvanceSteps(dt);
            }
            if (body && Profile.AdaptBody) AdaptBody(dt);
            SolveLegs();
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
            var turn = Quaternion.AngleAxis(Mathf.Clamp(yawRate * leadTime, -MaxTurnLead, MaxTurnLead), up);
            var center = f.position;
            for (var i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg == null || !leg.IsInitialized) continue;
                var rest = f.TransformPoint(leg.restLocal);
                var velocity = (rest - leg.lastRest) / dt;
                leg.lastRest = rest;
                if (velocity.sqrMagnitude > leg.Reach * leg.Reach * 400f) velocity = Vector3.zero;
                leg.restVelocity = Vector3.Lerp(leg.restVelocity, velocity, k);
                if (leg.restVelocity.sqrMagnitude > leg.Reach * leg.Reach * 0.0025f) moving = true;
                var shift = frameVelocity * leadTime;
                var maxLead = leg.Reach * p.MaxLead;
                if (shift.sqrMagnitude > maxLead * maxLead) shift = shift.normalized * maxLead;
                Probe(leg, KeepInReach(leg, center + turn * (rest - center) + shift, up), up);
            }
            IsMoving = moving;
            idleTime = moving ? 0f : idleTime + dt;
        }

        // đo vận tốc ngang và tốc độ quay quanh trục lên của khung, bỏ qua bước nhảy do dịch chuyển tức thời
        void TrackFrame(Transform f, Vector3 up, float dt, float k)
        {
            var pos = f.position;
            var forward = f.forward;
            var velocity = Vector3.ProjectOnPlane((pos - lastFramePos) / dt, up);
            if (velocity.sqrMagnitude > meanReach * meanReach * 400f) velocity = Vector3.zero;
            frameVelocity = Vector3.Lerp(frameVelocity, velocity, k);
            yawRate = Mathf.Lerp(yawRate, Vector3.SignedAngle(lastFrameForward, forward, up) / dt, k);
            lastFramePos = pos;
            lastFrameForward = forward;
        }

        // kéo điểm dự đoán về trong tầm với của gốc chân theo phương ngang, tránh đặt chân quá xa khi xoay gắt
        static Vector3 KeepInReach(LegChain leg, Vector3 point, Vector3 up)
        {
            var root = leg.upper.position;
            var limit = leg.Reach * 0.88f;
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
            var self = Frame;
            if (FootHit(leg, point, up, out var hit))
            {
                if (Drop(hit.point, up) > leg.Reach * p.EdgeDrop && InwardHit(leg, point, up, out var near)) hit = near;
                SetDesired(leg, hit);
                return;
            }
            if (InwardHit(leg, point, up, out hit))
            {
                SetDesired(leg, hit);
                return;
            }
            var hip = leg.upper.position;
            if (Climbing && (SurfaceProbe.Cast(hip, point - hip, leg.Reach * 1.1f, p.GroundMask, self, out hit) ||
                             SurfaceProbe.Cast(point, self.position - point, Vector3.Distance(point, self.position), p.GroundMask, self, out hit) ||
                             SurfaceProbe.Cast(point - up * (leg.Reach * 0.5f), self.position - point, Vector3.Distance(point, self.position), p.GroundMask, self, out hit)))
            {
                SetDesired(leg, hit);
                return;
            }
            leg.desired = point - up * (leg.Reach * 0.15f);
            leg.desiredNormal = up;
            leg.hasGround = false;
        }

        // tia thẳng xuống tại điểm dự đoán, chỉ nhận mặt chân đặt được
        bool FootHit(LegChain leg, Vector3 point, Vector3 up, out RaycastHit hit)
        {
            var p = Profile;
            var above = leg.Reach * p.RayAbove;
            return SurfaceProbe.Cast(point + up * above, -up, above + leg.Reach * p.RayBelow, p.GroundMask, Frame, out hit) && Usable(leg, hit, up);
        }

        // kéo dần điểm dự đoán về phía háng, lấy mặt đầu tiên đặt được và không thấp hơn hẳn mặt đang đứng
        bool InwardHit(LegChain leg, Vector3 point, Vector3 up, out RaycastHit hit)
        {
            var hip = leg.upper.position;
            var anchor = hip - up * Vector3.Dot(hip - point, up);
            var limit = leg.Reach * Profile.EdgeDrop;
            for (var i = 1; i <= 3; i++)
                if (FootHit(leg, Vector3.Lerp(point, anchor, i * 0.2f), up, out hit) && Drop(hit.point, up) <= limit) return true;
            hit = default;
            return false;
        }

        // mặt đặt được: không dốc quá giới hạn (trừ khi leo), trong tầm với, không bị tường che giữa háng và điểm đặt
        bool Usable(LegChain leg, RaycastHit hit, Vector3 up)
        {
            if (!Climbing && Vector3.Angle(hit.normal, up) > Profile.MaxFootSlope) return false;
            var hip = leg.upper.position;
            if ((hit.point - hip).sqrMagnitude > leg.Reach * leg.Reach) return false;
            var height = Mathf.Max(Vector3.Dot(hip - hit.point, up), leg.Reach * 0.2f);
            var over = hit.point + up * height - hip;
            return !SurfaceProbe.Cast(hip, over, over.magnitude, Profile.GroundMask, Frame, out _);
        }

        // độ sâu của điểm so với mặt phẳng khung đang đứng
        float Drop(Vector3 point, Vector3 up) => Vector3.Dot(Frame.position - point, up);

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
                    if (leg.State == LegState.Airborne)
                    {
                        leg.FootPosition = Vector3.Lerp(leg.FootPosition, leg.desired, 1f - Mathf.Exp(-10f * dt));
                        leg.FootNormal = leg.desiredNormal;
                    }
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
            for (var c = 0; c < count; c++)
            {
                var index = order[c];
                var leg = legs[index];
                var error = StepError(leg);
                var span = (leg.FootPosition - leg.upper.position).sqrMagnitude / (leg.Reach * leg.Reach);
                var minSpan = MinSpan(leg);
                var outOfRange = (span > 0.88f || span < minSpan * minSpan) && error > leg.Reach * 0.05f;
                var urgent = outOfRange || error > leg.Reach * UrgentError;
                if (stepping >= maxStepping && !urgent) continue;
                var need = leg.State == LegState.Airborne ? leg.hasGround
                    : !leg.hasGround || outOfRange || error > leg.Reach * p.StepThreshold || (settle && error > leg.Reach * p.IdleSettleThreshold);
                if (!need) continue;
                if (error > leg.Reach * 3f)
                {
                    leg.FootPosition = leg.desired;
                    leg.FootNormal = leg.desiredNormal;
                    continue;
                }
                if (NeighborStepping(leg) && !urgent) continue;
                if (settle && stepping > 0) break;
                if (!leg.hasGround)
                {
                    leg.State = LegState.Airborne;
                    continue;
                }
                leg.State = LegState.Stepping;
                leg.stepFrom = leg.FootPosition;
                leg.stepT = 0f;
                stepping++;
            }
            SteppingCount = stepping;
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
                var speedUp = 1f + leg.restVelocity.magnitude / Mathf.Max(0.01f, leg.Reach) * 0.25f;
                leg.stepT = Mathf.Min(1f, leg.stepT + dt * speedUp / p.StepDuration);
                var t = leg.stepT;
                var s = t * t * (3f - 2f * t);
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
            return StepError(leg) + (span > 0.88f || span < minSpan * minSpan ? leg.Reach * 10f : 0f);
        }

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
                if (leg == null || !leg.IsInitialized || (leg.neighbors != null && leg.neighbors.Length > 0)) continue;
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
            body.SetPositionAndRotation(basePos + up * bodyHeight, tilt * parentRot * bodyBindRot);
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
