# VTC Multi-Leg Locomotion

Locomotion procedural cho sinh vật nhiều chân (kiến, nhện, bọ, mech): mỗi chân tự bước bằng IK riêng,
thân bám và nghiêng theo mặt đất, motor đi trên mặt bất kỳ kể cả tường và trần.

## Cài đặt

Unity ▸ **Window ▸ Package Manager ▸ + ▸ Add package from git URL**:

```
https://github.com/vtcong2299/VTC_MultiLeg.git
```

Dùng URL không gắn tag để Bootstrap tự báo khi có bản mới.

Phụ thuộc `com.vtcong.singleton` và `com.vtcong.custombehaviour`. Thiếu package nào thì Bootstrap tự
cài lần mở Editor kế tiếp (khai báo trong `vtcongDependencies` của `package.json`). Trong lúc thiếu,
assembly của package không biên dịch nên không báo lỗi đỏ.

Hoặc trong project đã có VTC Orther: **VTC ▸ Add Package ▸ Multi-Leg Locomotion**.

## Setup một sinh vật mới

**VTC ▸ Multi-Leg ▸ Creature Setup** (hoặc chuột phải component `LegLocomotion` ▸ Creature Setup):

1. Kéo model vào ô *Model / sinh vật* (object trong scene hoặc prefab, đầu hướng về +Z).
2. Chọn cách dò chân: theo bone gốc mỗi chân (regex, ví dụ `Leg_[A-Za-z]+_1_[LR]`) hoặc theo tên từng
   đốt (`Leg_L1_Femur`...). Kiến, nhện có gối nhô cao thì tắt *Khớp đầu là háng*.
3. Bấm **Dò thử**: bảng kết quả liệt kê từng chân, số đốt IK, đầu, đuôi, lỗi và cảnh báo hướng model.
4. Bấm **Setup**: tạo gốc rỗng bọc model, gắn `SurfaceMotor`, `LegLocomotion`, `BodySegments`,
   `CreatureKeyboardInput` (khi có Input System), điền mọi tham chiếu, tạo `BehaviourManager` nếu scene
   chưa có. Ctrl+Z hoàn tác cả bước.
5. Vào Play, chọn sinh vật để xem gizmo; chỉnh `StanceWidth`, `moveSpeed`, profile cho vừa.

Script điều khiển của game chỉ cần gọi `motor.SetMoveInput(hướng)` mỗi frame; `CreatureKeyboardInput`
là bản mẫu dùng WASD.

## Thành phần

| Thành phần | Việc |
|---|---|
| `LegLocomotion` | Đặt bước chân, nâng hạ và nghiêng thân, giải IK. Chạy trong `LateUpdate` sau Animator. |
| `SurfaceMotor` | Di chuyển gốc sinh vật bám mặt bên dưới, quay theo hướng đi, tuỳ chọn leo tường. |
| `BodySegments` | Thân nhiều khúc: chuỗi cổ-đầu nhìn theo hướng (camera), chuỗi đuôi nhiều đốt kéo theo có độ trễ, thân nghiêng vào trong khi ôm cua hoặc xoay người. |
| `BodyRigDetector` | Dò chuỗi đầu `Neck(_số)?|Head` và chuỗi đuôi `(Abdomen|Tail)_số` theo tên bone. |
| `LocomotionProfile` | ScriptableObject chứa thông số bước và thân. Bỏ trống thì dùng giá trị mặc định. |
| `LegRigDetector` | `Detect`: dò chân theo tên từng bone, mặc định `Leg_(L|R)(số)_(Coxa|Femur|Tibia|Tarsus|Tip)`. `DetectChains`: chỉ cần tên bone gốc mỗi chân, đi xuống bone con tới ngọn; thiếu bone mũi chân thì tự tạo từ đỉnh mesh skin. |
| `CreatureKeyboardInput` | Điều khiển mẫu: WASD theo camera, C bật leo tường, đầu nhìn theo camera. Chỉ có khi project cài Input System. |
| `PlaceholderCreatureBuilder` | Dựng kiến và nhện bằng primitive để thử khi chưa có model. |

`LegLocomotion` không phụ thuộc `SurfaceMotor`: gốc sinh vật có thể do bất kỳ controller nào di chuyển
(CharacterController, Rigidbody, NavMeshAgent). Chân đọc vận tốc từ chuyển động của gốc.

## Dùng nhanh

```csharp
var legs = new List<LegChain>();
var errors = new List<string>();
LegRigDetector.Detect(root, LegRigDetector.DefaultPattern, legs, errors);

var locomotion = root.gameObject.AddComponent<LegLocomotion>();
locomotion.Configure(root, legs.ToArray());
locomotion.Initialize();

var motor = root.gameObject.AddComponent<SurfaceMotor>();
motor.SetMoveInput(cameraRelativeDirection);
```

- `SetMoveInput` nhận hướng trên mặt phẳng ngang của world, dài tối đa 1. Khi đang bám tường, motor
  xoay hướng này theo mặt tường: đẩy về phía tường thì đi lên tường.
- Dịch chuyển tức thời: `motor.Teleport(pos, rot)` rồi `locomotion.SnapFeet()`.
- Khoá hướng thân: `motor.SetFacing(cameraForward)` giữ thân quay theo hướng đó, vẫn đi ngang, đi lùi
  theo `SetMoveInput`; `motor.ClearFacing()` trả về quay theo hướng đi.
- Ba kiểu khoá camera thường dùng (xem `MultiLegDemo`, phím V): đầu nhìn theo camera
  (`segments.SetLookDirection`), thân xoay theo camera (`SetFacing` + `SetLookDirection`), không khoá
  (`ClearFacing`, đầu `SetLookDirection` theo hướng đi để quay trước khi rẽ, đứng yên thì `ClearLook`).
- `LegChain.targetOverride` ép một chân theo Transform (với đồ, đánh, chạm vật).

## Dùng model có sẵn

Model đặt tên bone tuỳ ý (ví dụ `Leg_front_1_L` > `Leg_front_2_L` > `Leg_front_3_L`) thì dò theo bone gốc:

```csharp
LegRigDetector.DetectChains(root, "Leg_[A-Za-z]+_1_[LR]", legs, errors, firstJointIsHip: false);
```

- Số khớp quyết định vai trò: 3 khớp là đùi, ống, mũi; 4 khớp thì mặc định khớp đầu là háng xoay
  ngang, gối gập ở khớp 3; từ 5 khớp thì dùng IK 3 đốt.
- Muốn gối gập ở khớp thứ 2 (gối nhô cao trên thân như kiến, nhện) thì truyền
  `firstJointIsHip: false`: khớp 1 là đùi, khớp 2 là gối, khớp 3 là cổ chân, giải IK 3 đốt.
- Chân trong bind pose khép sát thân: đặt `LegLocomotion.StanceWidth` > 1 (trước `Initialize`) để dãn
  điểm đặt chân sang hai bên.
- Bone ngọn chưa có bone mũi chân: mũi chân là đỉnh mesh xa nhất theo hướng bone ngọn. Cần bật
  **Read/Write** trong import setting của model, nếu không chân sẽ ngắn mất một đốt.
- Tư thế bind duỗi chân gần thẳng thì điểm nghỉ được kéo vào trong (82% tầm với) để chân còn tầm bước.
- Chân có đốt dưới ngắn hơn đốt trên không gập sát háng được; chân bước sớm khi gần giới hạn này.

Sample Demo có ví dụ với model `ant_3` trong project (trường `modelPrefab` của `MultiLegDemo`).

## Thân nhiều khúc

```csharp
var head = new List<Transform>();
var tail = new List<Transform>();
BodyRigDetector.Detect(root, head, tail);
var segments = root.gameObject.AddComponent<BodySegments>();
segments.Configure(head.ToArray(), tail.ToArray(), locomotion);
segments.Initialize();

segments.SetLookDirection(camera.transform.forward);
```

- Đầu: góc nhìn chia đều cho các khớp trong chuỗi cổ-đầu, giới hạn bởi `maxLookYaw`, `maxLookUp`,
  `maxLookDown`. Nhìn ra sau quá giới hạn thì đầu dừng ở góc tối đa, thân không xoay theo.
- Đuôi: mỗi đốt đuổi theo hướng đốt trước (`tailStiffness`), không gập quá `maxTailBend`.
- Nghiêng: góc = tốc độ x tốc độ quay x `leanPerAcceleration` + tốc độ quay x `spinLean`, giới hạn
  `maxBank`. Góc này được đưa vào `LegLocomotion.BodyLean`, áp lên thân trước khi giải IK nên chân
  vẫn bám đất.
- Chân phải gắn vào khúc thân chính (khúc `LegLocomotion` điều khiển). Chân gắn trên đốt đuôi
  chưa được hỗ trợ.

## Leo tường

Bật `SurfaceMotor.ClimbWalls`. Motor dò 5 tia dưới thân, 1 tia phía trước để bắt tường (góc lõm) và
1 tia vòng ngược dưới mép để bắt mặt bên kia (góc lồi), rồi xoay trục lên của gốc theo pháp tuyến
trung bình. Chân dùng cùng trục lên đó nên tự bám theo. Tắt leo thì mặt dốc hơn `maxWalkAngle` chặn
đường đi.

Giới hạn đã biết: ở góc lõm sát chân tường, cặp chân sau có thể bị gập sát háng khoảng 0.3 giây khi
thân đang xoay lên tường.

## Sample

**Demo**: kiến (IK 2 đốt) và nhện (IK 3 đốt) trên sân có vùng gồ ghề, đá, dốc 20°, bậc thang, tường
cao 2.5 m. WASD di chuyển theo camera, chuột phải xoay, Tab đổi con, C bật leo, P tự chạy theo lộ trình.
Scene cần `BehaviourManager`, đã có sẵn trong scene mẫu.
