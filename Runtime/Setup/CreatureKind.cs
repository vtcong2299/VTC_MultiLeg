using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Vtcong.MultiLeg
{
    public enum CreatureKind
    {
        Auto,
        Insect,
        Spider,
        Quadruped,
        Biped,
        Humanoid,
        Centipede,
        Larva
    }

    // cách setup một loài: chân, nhịp bước, thân đi theo vệt
    public struct CreaturePreset
    {
        public CreatureKind kind;
        public string label;
        public string motion;
        public GaitMode gait;
        public bool procedural;
        public bool animatorPose;
        public float stanceWidth;
        public float stanceLength;
        public bool segmentTrail;
        public TrailWave wave;
        public float waveAmplitude;
        public bool restOnSegment;
        public bool climb;
        public bool forwardOnly;
        public float speedPerReach;
    }

    public static class CreatureClassifier
    {
        public static readonly CreatureKind[] Kinds =
        {
            CreatureKind.Insect, CreatureKind.Spider, CreatureKind.Quadruped, CreatureKind.Biped, CreatureKind.Humanoid, CreatureKind.Centipede,
            CreatureKind.Larva
        };

        // đoán loài theo số chân, số khớp, Humanoid Avatar và số đốt thân
        public static CreatureKind Classify(IList<LegChain> legs, bool humanoid, int segments)
        {
            if (humanoid) return CreatureKind.Humanoid;
            var count = legs?.Count ?? 0;
            if (count == 0) return segments >= 3 ? CreatureKind.Larva : CreatureKind.Auto;
            var single = 0;
            for (var i = 0; i < count; i++)
                if (legs[i] != null && legs[i].SingleJoint) single++;
            if (single * 2 > count) return CreatureKind.Larva;
            if (count > 8) return CreatureKind.Centipede;
            if (count >= 7) return CreatureKind.Spider;
            if (count >= 5) return CreatureKind.Insect;
            if (count >= 3) return CreatureKind.Quadruped;
            return CreatureKind.Biped;
        }

        // thông số setup của một loài
        public static CreaturePreset Preset(CreatureKind kind)
        {
            var p = new CreaturePreset
            {
                kind = kind, label = "Chưa rõ", motion = "Bước tự do theo độ lệch chân.", gait = GaitMode.Free, procedural = true, stanceWidth = 1.4f,
                stanceLength = 1.5f, waveAmplitude = 0.25f, climb = true, speedPerReach = 1.2f
            };
            switch (kind)
            {
                case CreatureKind.Insect:
                    p.label = "Côn trùng 6 chân (kiến, bọ)";
                    p.motion = "Nhịp tripod: 3 chân chéo nhau (trước-sau bên này, giữa bên kia) bước cùng lúc, thân bám và nghiêng theo địa hình, leo được tường.";
                    p.gait = GaitMode.Alternate;
                    p.speedPerReach = 1.2f;
                    break;
                case CreatureKind.Spider:
                    p.label = "8 chân (nhện, robot nhện)";
                    p.motion = "Nhịp wave: mỗi bên từng chân nối nhau từ sau ra trước, hai bên lệch nửa nhịp; bước dài, thân thấp, leo được tường.";
                    p.gait = GaitMode.Wave;
                    p.stanceWidth = 1.2f;
                    p.stanceLength = 1.3f;
                    p.speedPerReach = 1.1f;
                    break;
                case CreatureKind.Quadruped:
                    p.label = "4 chân (thú, robot 4 chân)";
                    p.motion = "Nhịp trot: hai cặp chân chéo nhau bước luân phiên, thân giữ ngang và nâng hạ theo bậc, không leo tường.";
                    p.gait = GaitMode.Alternate;
                    p.stanceWidth = 1f;
                    p.stanceLength = 1.1f;
                    p.climb = false;
                    p.speedPerReach = 1.1f;
                    break;
                case CreatureKind.Biped:
                    p.label = "2 chân không Avatar (robot 2 chân, chim)";
                    p.motion = "Hai chân bước luân phiên trái phải theo nhịp, thân hạ theo chân thấp hơn; không giữ thăng bằng như người, có animation thì nên dùng Humanoid.";
                    p.gait = GaitMode.Alternate;
                    p.stanceWidth = 1f;
                    p.stanceLength = 1f;
                    p.climb = false;
                    p.speedPerReach = 1f;
                    break;
                case CreatureKind.Humanoid:
                    p.label = "Người (Humanoid Avatar)";
                    p.motion = "Animator lo dáng đi; package chỉ đặt bàn chân khớp mặt đất (bậc, dốc) và hạ hông theo chân thấp hơn.";
                    p.procedural = false;
                    p.animatorPose = true;
                    p.stanceWidth = 1f;
                    p.stanceLength = 1f;
                    p.climb = false;
                    p.speedPerReach = 1.5f;
                    break;
                case CreatureKind.Centipede:
                    p.label = "Nhiều chân, thân nhiều đốt (rết, cuốn chiếu)";
                    p.motion = "Các đốt thân đi theo vệt của đầu và uốn sang hai bên; chân bước nhịp wave lan dọc thân, điểm đứng của chân đi theo đốt. Chỉ bò về phía đầu, rẽ theo vòng cung chứ không xoay tại chỗ.";
                    p.gait = GaitMode.Wave;
                    p.stanceWidth = 1.2f;
                    p.stanceLength = 1f;
                    p.segmentTrail = true;
                    p.wave = TrailWave.Lateral;
                    p.waveAmplitude = 0.3f;
                    p.forwardOnly = true;
                    p.restOnSegment = true;
                    p.speedPerReach = 3f;
                    break;
                case CreatureKind.Larva:
                    p.label = "Sâu, ấu trùng (không chân hoặc chân 1 khớp)";
                    p.motion = "Các đốt bò theo vệt của đầu, co giãn theo sóng chạy từ đuôi lên đầu (đốt dồn lại thì phình ra); chân mấu ngắn chỉ chĩa xuống đất. Chỉ bò về phía đầu, rẽ theo vòng cung chứ không xoay tại chỗ.";
                    p.stanceWidth = 1f;
                    p.stanceLength = 1f;
                    p.segmentTrail = true;
                    p.wave = TrailWave.Squash;
                    p.waveAmplitude = 0.18f;
                    p.restOnSegment = true;
                    p.forwardOnly = true;
                    p.climb = false;
                    p.speedPerReach = 6f;
                    break;
            }
            return p;
        }

        // mô tả kiểu xương: số chân theo số khớp, có háng, có Avatar, số đốt thân
        public static string DescribeRig(IList<LegChain> legs, bool humanoid, int segments)
        {
            var sb = new StringBuilder();
            int one = 0, two = 0, three = 0, hips = 0;
            var count = legs?.Count ?? 0;
            for (var i = 0; i < count; i++)
            {
                var leg = legs[i];
                if (leg == null) continue;
                if (leg.SingleJoint) one++;
                else if (leg.UsesThreeBone) three++;
                else two++;
                if (leg.hip) hips++;
            }
            sb.Append(count == 0 ? "không có chân" : $"{count} chân");
            if (one > 0) sb.Append($", {one} chân 1 khớp");
            if (two > 0) sb.Append($", {two} chân IK 2 đốt");
            if (three > 0) sb.Append($", {three} chân IK 3 đốt");
            if (hips > 0) sb.Append($", {hips} chân có háng xoay");
            if (segments > 0) sb.Append($", thân {segments} đốt");
            if (humanoid) sb.Append(", Humanoid Avatar");
            return sb.ToString();
        }

        // tầm với trung bình của các chân
        public static float MeanReach(IList<LegChain> legs)
        {
            var count = legs?.Count ?? 0;
            if (count == 0) return 0f;
            var sum = 0f;
            for (var i = 0; i < count; i++) sum += legs[i].MeasureReach();
            return sum / count;
        }

        // tốc độ di chuyển gợi ý: theo tầm với chân, sinh vật không chân thì theo chiều dài đốt
        public static float SuggestedSpeed(CreatureKind kind, IList<LegChain> legs, float segmentLength)
        {
            var preset = Preset(kind);
            var reach = MeanReach(legs);
            return reach > 0f && kind != CreatureKind.Larva ? reach * preset.speedPerReach : Mathf.Max(0.3f, segmentLength * 4f);
        }
    }
}
