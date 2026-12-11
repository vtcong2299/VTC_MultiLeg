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

1. Kéo vào ô *Model / sinh vật*: model fbx, prefab (sửa thẳng asset), object trong scene hoặc trong
   Prefab Mode.
2. Chọn cách dò chân: theo bone gốc mỗi chân (regex, ví dụ `Leg_[A-Za-z]+_1_[LR]`) hoặc theo tên từng
   đốt (`Leg_L1_Femur`...). Kiến, nhện có gối nhô cao thì tắt *Khớp đầu là háng*.
3. Chọn *Ai di chuyển gốc*. Mặc định tự nhận: object (hoặc cha) có `Rigidbody`, `CharacterController`
   hoặc `NavMeshAgent` thì dùng controller có sẵn của game.
4. Bấm **Dò thử**: đánh giá kiểu xương (số chân theo số khớp, có háng, Humanoid Avatar, số đốt thân),
   đoán loài và cách loài đó di chuyển (nhịp bước, thân theo vệt, tốc độ gợi ý), rồi liệt kê từng chân,
   đầu, đuôi, lỗi.
5. Bấm **Setup** (dùng loài ở ô *Loài*, mặc định Auto là loài vừa đoán), hoặc bấm một nút trong
   **Setup nhanh theo loài**: kiến, nhện, 4 chân, robot 2 chân, người (Humanoid), rết, sâu.
   Nút loài đặt luôn cách dò, Stance, leo tường, nhịp bước, `SegmentTrail` và tạo
   `LocomotionProfile_<loài>.asset` cạnh model nếu chưa có profile. Ctrl+Z hoàn tác cả bước (trừ khi sửa prefab asset và đổi Read/Write của model).

| | Sinh vật đứng riêng (SurfaceMotor) | Player có controller sẵn |
|---|---|---|
| Gốc | Tạo gốc rỗng bọc model | Object đang có Rigidbody / CharacterController / NavMeshAgent |
| Component thêm | `SurfaceMotor`, `LegLocomotion`, `BodySegments`, `CreatureKeyboardInput` | `LegLocomotion`, `BodySegments` |
| Việc khác | Tạo `BehaviourManager` nếu scene chưa có | Bật Interpolate cho Rigidbody nếu đang tắt |

Cả hai trường hợp: đầu model nằm phía -Z của gốc thì tự xoay phần model chứa đầu 180°, các object khác
của gốc giữ nguyên. Animator có controller thì tư thế gốc của chân lấy từ Animator.

Giá trị mặc định khi setup (cũng là mặc định khi tự thêm component):

| Component | Mặc định |
|---|---|
| `LegLocomotion` | `Stance Width` 1.4, `Stance Length` 1.5, `Ground Model` bật, `Climb Walls` bật, `IK Weight` 1, tư thế gốc theo Animator nếu có |
| `BodySegments` | đầu: `Max Look Yaw` 55, `Max Look Up` 35, `Max Look Down` 30, `Look Speed` 360; đuôi: `Tail Stiffness` 10, `Max Tail Bend` 35; nghiêng: `Lean Per Acceleration` 25, `Spin Lean` 5, `Max Bank` 20, `Lean Smoothing` 6 |
| `CreatureCameraLock` | `BodyFollow` |

Ô *Stance Length* của tool để 0 thì tự tính theo khoảng cách giữa các chân cùng bên.

Chạy lại Setup trên object đã setup không ghi đè chỉnh tay (danh sách chân, chỉnh riêng từng chân,
`StanceWidth`, `moveSpeed`, profile, chuỗi đầu đuôi); bật *Ghi đè cấu hình có sẵn* để dò lại từ đầu.

Với controller có sẵn, giữ tốc độ di chuyển trong tầm chân theo kịp (Dò thử ghi con số gợi ý), và clip
Animator không nên key bone chân vì IK ghi đè lên. Sinh vật dùng `SurfaceMotor` thì script điều khiển
chỉ cần gọi `motor.SetMoveInput(hướng)` mỗi frame; `CreatureKeyboardInput` là bản mẫu dùng WASD.

## Khoá camera

`CreatureCameraLock` (Creature Setup gắn sẵn) có ba kiểu, đổi bằng `Mode` hoặc `NextMode()`:

| Kiểu | Thân | Đầu |
|---|---|---|
| `HeadLook` | Quay theo hướng đi | Nhìn theo camera (giới hạn góc của `BodySegments`) |
| `BodyFollow` | Luôn quay theo hướng camera, kể cả đứng yên; đi ngang, đi lùi theo input | Nhìn theo camera |
| `Free` | Quay theo hướng đi | Nhìn theo hướng đi, đứng yên thì nhìn thẳng |

Sinh vật bật `ForwardOnly` (sâu, rết) không ngoảnh riêng đầu được, nên ở `HeadLook` thân cũng bò vòng theo hướng
camera như `BodyFollow` (`LocksBody` trả true), đầu nhìn trước rồi thân duỗi theo.

Với `SurfaceMotor`, component tự gọi `SetFacing` / `ClearFacing`. Với controller riêng của game, đọc
hai giá trị khi xoay thân và báo hướng đi mỗi frame:

```csharp
cameraLock.SetMoveDirection(moveDir);                       // trong Update
var lockBody = cameraLock && cameraLock.LocksBody;          // trong FixedUpdate
if (isMoving || lockBody)
    rb.MoveRotation(Quaternion.RotateTowards(rb.rotation,
        Quaternion.LookRotation(lockBody ? cameraLock.FacingDirection : moveDir), rotateSpeed * dt));
```

Camera mặc định là `Camera.main`; game dùng camera khác thì gán `cameraLock.View`.

## Thành phần

| Thành phần | Việc |
|---|---|
| `LegLocomotion` | Đặt bước chân, nâng hạ và nghiêng thân, giải IK. Chạy trong `LateUpdate` sau Animator. |
| `SurfaceMotor` | Di chuyển gốc sinh vật bám mặt bên dưới, quay theo hướng đi, tuỳ chọn leo tường. |
| `BodySegments` | Thân nhiều khúc: chuỗi cổ-đầu nhìn theo hướng (camera), chuỗi đuôi nhiều đốt kéo theo có độ trễ, thân nghiêng vào trong khi ôm cua hoặc xoay người. |
| `SegmentTrail` | Sâu, rết, rắn: các đốt thân đi theo vệt của đầu, kèm sóng co duỗi khi bò. |
| `BodyRigDetector` | Dò chuỗi đầu `Neck(_số)?|Head` và chuỗi đuôi `(Abdomen|Tail)_số` theo tên bone. |
| `LocomotionProfile` | ScriptableObject chứa thông số bước và thân. Bỏ trống thì dùng giá trị mặc định. |
| `LegRigDetector` | `Detect`: dò chân theo tên từng bone, mặc định `Leg_(L|R)(số)_(Coxa|Femur|Tibia|Tarsus|Tip)`. `DetectChains`: chỉ cần tên bone gốc mỗi chân, đi xuống bone con tới ngọn (từ 2 khớp); thiếu bone mũi chân thì tự tạo từ đỉnh mesh skin. `DetectHumanoid`: 2 chân từ Humanoid Avatar. |
| `CreatureKeyboardInput` | Điều khiển mẫu: WASD theo camera, C bật leo tường, V đổi kiểu khoá camera. Chỉ có khi project cài Input System. |
| `CreatureCameraLock` | Ba kiểu khoá camera: đầu nhìn theo, thân xoay theo, không khoá. |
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
- Sâu, rết, rắn: bật `motor.ForwardOnly`. Sinh vật chỉ bò về phía đầu, rẽ theo vòng cung bán kính
  `TurnRadius`, không xoay tại chỗ nên thân đi theo vệt không bị vặn. Khi khoá hướng (`SetFacing`) mà không
  có input, nó tự bò vòng hẹp (tốc độ `alignCreep`, bán kính `TurnRadius` x `AlignRadius`, mặc định 0.35 nên gần như
  quay tại chỗ) tới khi đầu đúng hướng liên tục 0.25 giây, nên camera đang xoay đều thì nó bò đều theo, không
  ngắt. Tốc độ lúc quay tỉ lệ góc lệch (đủ tốc khi lệch từ 30 độ), tới gần thì chậm dần. Quay xong nó bò thẳng để
  thân duỗi theo: quãng duỗi cộng dồn theo góc đã quay (quay 120 độ trở lên mới dùng hết `StraightenDistance`,
  thường bằng chiều dài thân), dừng khi thân hết gập (`SegmentTrail.Bend` dưới 4 độ). Motor đo độ gập qua
  `Trail` (tự tìm `SegmentTrail` trong con, Creature Setup tự gán); không có trail thì chỉ quay, không duỗi.
  Preset Centipede và Larva tự bật.
- Bò lùi khi khoá hướng: sinh vật `ForwardOnly` đang `SetFacing` mà input ngược hướng khoá (bấm S khi khoá camera)
  thì bò lùi, đầu vẫn hướng về camera, để vừa lùi vừa tấn công. Tốc độ lùi là `ReverseSpeed` (so với `MoveSpeed`,
  mặc định 0.6, 0 = tắt, quay đầu bò vòng như cũ); `IsReversing` báo đang lùi. Lùi chéo thì đầu nghiêng ngược
  hướng lùi. `SegmentTrail` đẩy các đốt ra sau, mỗi khớp gập tối đa 25 độ và thân tự duỗi thẳng theo đầu khi lùi.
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
- Với `BodySegments`, chân phải gắn vào khúc thân chính (khúc `LegLocomotion` điều khiển). Thân có
  chân trên nhiều đốt (sâu, rết) dùng `SegmentTrail`, xem mục Sâu, rết.

## Đặt chân

Các thông số trong `LocomotionProfile` quyết định độ thưa của bước và chỗ chân được đặt:

| Thông số | Mặc định | Ý nghĩa |
|---|---|---|
| `StepThreshold` | 0.4 | Chân lệch khỏi đích bao nhiêu (tính theo tầm với) thì bước. Tăng lên để bước thưa, dài hơn. |
| `StepLead` | 1 | Đặt chân đón trước theo vận tốc và tốc độ xoay, tính bằng số lần thời gian một bước. |
| `MaxLead` | 0.45 | Giới hạn đoạn đón trước (tính theo tầm với). |
| `MaxFootSlope` | 60 | Khi không leo, bỏ chỗ đặt chân dốc hơn góc này (mặt tường đứng). |
| `EdgeDrop` | 0.35 | Đích rơi thấp hơn thân quá mức này (gần mép bậc) thì kéo chân vào phía trong mép. |
| `IdleSettleDelay` | 0.08 | Dừng bao lâu (giây) thì bắt đầu xếp chân về tư thế đứng. |
| `IdleSettleSpeed` | 1.6 | Bước nhanh gấp mấy lần khi xếp chân lúc dừng. |

- Khi xoay tại chỗ, đích bước được xoay trước quanh tâm thân nên chân giữ dang rộng, không gập vào bụng.
- Đích bước chỉ được nhận khi từ háng nhìn thẳng tới chân không vướng gì, nên chân không xuyên qua tường
  ở hành lang hẹp hoặc góc phòng.
- Chân lệch đích quá xa thì bước ngay, bỏ qua giới hạn số chân bước cùng lúc. Chân sắp duỗi hết, bị
  gập hoặc vừa chạm đất thì bỏ qua cả luật hai chân kề nhau không bước cùng lúc.
- Chạy nhanh thì nhịp bước tăng, độ dài bước giữ nguyên. Giới hạn hợp lý khoảng 15 lần tầm với chân mỗi
  giây; nhanh hơn thì chân sau bị kéo duỗi một phần thời gian.
- Các chân cùng bên chụm vào nhau khi chạy nhanh: tăng `LegLocomotion.StanceLength` (1.3 đến 1.6) để dãn
  điểm đứng theo chiều trước sau. Creature Setup tự tính khi ô Stance Length để 0.

Trên `LegLocomotion`:

| Thuộc tính | Ý nghĩa |
|---|---|
| `ClimbWalls` | Cho chân bám tường đứng. Có `SurfaceMotor` thì dùng chung cờ của motor. Với controller của game, chỉ chân bám; việc xoay thân lên tường do controller lo. |
| `IsAirborne` | Thân đang bay: mặt đất dưới các điểm đứng xa hơn độ cao lúc đứng (tự học) quá 0.35 tầm với. Mọi chân co lên và bay theo thân. |
| `ForceAirborne` | Controller của game gán `!isGrounded` để báo bay chính xác hơn, ví dụ ngay lúc vừa bật nhảy. |
| `Ground Model` | Bật (mặc định): mũi chân trong bind pose lơ lửng trên đáy collider của gốc thì hạ thân xuống cho chân chạm đất khi `Initialize`. Không phụ thuộc độ cao lúc sinh ra. |
| `StanceLength` | Dãn điểm đứng theo chiều trước sau, giữ độ dang ngang. Các chân cùng bên còn được giữ cách nhau ít nhất 0.2 tầm với khi bước. |

## Loài và preset

`CreatureClassifier.Classify(legs, humanoid, segments)` đoán loài, `CreatureClassifier.Preset(kind)` trả
cách setup, `LocomotionProfile.ApplyPreset(kind)` hoặc `LocomotionProfile.Create(kind)` đặt thông số bước:

| Loài | Nhận khi | Di chuyển |
|---|---|---|
| `Insect` | 5-6 chân | Tripod (`Alternate`), leo tường |
| `Spider` | 7-8 chân | `Wave`, bước dài, leo tường |
| `Quadruped` | 3-4 chân | Trot (`Alternate`), không leo |
| `Biped` | 2 chân, không Avatar | Hai chân luân phiên |
| `Humanoid` | Humanoid Avatar | Chỉ đặt chân, Animator lo dáng đi |
| `Centipede` | Trên 8 chân | `SegmentTrail` uốn `Lateral`, chân `Wave`, điểm đứng theo đốt |
| `Larva` | Không chân (từ 3 đốt) hoặc phần lớn chân 1 khớp | `SegmentTrail` co giãn `Squash`, chân mấu theo đốt |

Đốt thân được dò bằng `BodyRigDetector.DetectSegments` theo tên `Seg_1`, `Segment2`, `Body_3`...
(không có thì lấy chuỗi đuôi). `PlaceholderCreatureBuilder.BuildSegmented` dựng sâu, rết bằng primitive.

## Nhịp bước

`LocomotionProfile.Gait` chọn cách các chân thay nhau bước:

| Gait | Dùng cho | Cách bước |
|---|---|---|
| `Free` (mặc định) | Mọi loài | Chân lệch khỏi đích quá `StepThreshold` thì bước, hai chân kề nhau không bước cùng lúc. |
| `Alternate` | Kiến, bọ 6 chân (tripod), 4 chân (trot), 2 chân | Hai nhóm chân chéo nhau bước luân phiên. |
| `Wave` | Nhện 8 chân, rết | Mỗi bên, từng chân nối nhau bước từ sau ra trước; hai bên lệch nửa chu kỳ. |

- Chu kỳ ngắn lại khi chạy nhanh, để mỗi chân tới lượt trước khi lệch quá xa.
- Đứng yên thì vẫn xếp chân theo cách `Free`. Chân duỗi quá tầm, bị gập hoặc lệch quá 0.6 tầm với vẫn
  bước ngay, không chờ lượt.
- `LegChain.gaitPhase` (0 đến 1) đặt tay pha của một chân; -1 là tự tính theo vị trí chân.
- Pha được tính trong `Initialize`; đổi `Gait` lúc đang chơi thì gọi lại `Initialize`.

## Sâu, rết

- Chân 1 khớp: `LegChain` chỉ cần `upper` và `tip`, bỏ trống `lower`. IK chỉ xoay xương `upper` chĩa về
  điểm đặt chân. `LegRigDetector.DetectChains` nhận chuỗi 2 khớp.
- `SegmentTrail`: các đốt thân đi theo vệt mà điểm dẫn đầu (`head`, mặc định gốc) đã qua, giữ khoảng
  cách và độ cao gốc của từng đốt, kèm sóng co duỗi khi đang bò:
  - `waveMode = Squash` (mặc định): đốt dồn lại thì phình ra, giãn ra thì thon lại, sóng chạy từ đuôi
    lên đầu (ấu trùng, sâu bướm). Chỉ đổi cỡ đốt khi các đốt không lồng nhau trong cây transform.
  - `waveMode = Vertical`: gù lên chạy từ đuôi ra đầu (sâu đo).
  - `waveMode = Lateral`: uốn sang hai bên (rắn, rết).
  - `waveAmplitude = 0` tắt sóng.
- Chân gắn trên các đốt: bật `LegLocomotion.RestOnSegment` để điểm đứng của chân đi theo đốt chứa chân
  thay vì theo gốc.
- `SegmentTrail` chạy trước `LegLocomotion`, nên đừng để `LegLocomotion.Body` là một đốt trong vệt (ví dụ
  đặt `Body` là đầu), nếu không hai component cùng điều khiển một transform.

```csharp
var trail = root.gameObject.AddComponent<SegmentTrail>();
trail.Configure(root, segments);
var locomotion = root.gameObject.AddComponent<LegLocomotion>();
locomotion.Configure(root, legs, head);
locomotion.RestOnSegment = true;
```

## Người và robot 2 chân

Bộ bước tự động hợp với nhiều chân, không hợp với nhân vật 2 chân cần giữ thăng bằng. Với nhân vật có
animation, dùng chế độ chỉ đặt chân:

- `Procedural` tắt: Animator lo dáng đi. Mỗi frame, bàn chân của animation được nâng hạ theo độ cao mặt
  đất dưới nó so với đáy collider của gốc (bậc thang, dốc), thân hạ xuống bằng chân ở chỗ thấp nhất.
- `PoseSource = Animator` để đọc dáng từ animation.
- `LegRigDetector.DetectHumanoid(animator, legs, errors)` lấy đùi, cẳng, bàn chân từ Humanoid Avatar.
  Creature Setup có cách dò `Humanoid Avatar`, tự tắt `Procedural` và chọn `Animator`.

## Đổi dạng lúc đang chơi

- Tắt `LegLocomotion` (hoặc tắt GameObject) trả xương chân và thân về bind pose. Bật lại thì tự
  `Initialize` lại từ bind pose.
- Gọi lại `Configure` rồi `Initialize` để đổi bộ chân; gọi `Initialize` nhiều lần không làm sai số đo.
- Mỗi dạng nên là một prefab model có sẵn `LegLocomotion` và `BodySegments` hoặc `SegmentTrail` của nó;
  controller của game chỉ bật dạng này, tắt dạng kia.
- Mỗi loài nên có một `LocomotionProfile` riêng (bước, nhịp bước, thân).

## Leo tường

Bật `SurfaceMotor.ClimbWalls`. Motor dò 5 tia dưới thân, 1 tia phía trước để bắt tường (góc lõm) và
1 tia vòng ngược dưới mép để bắt mặt bên kia (góc lồi), rồi xoay trục lên của gốc theo pháp tuyến
trung bình. Chân dùng cùng trục lên đó nên tự bám theo. Tắt leo thì mặt dốc hơn `maxWalkAngle` chặn
đường đi.

Giới hạn đã biết: ở góc lõm sát chân tường, cặp chân sau có thể bị gập sát háng khoảng 0.3 giây khi
thân đang xoay lên tường.

## Sample

**Demo**: mỗi loài một con, setup theo preset loài: kiến 6 chân (tripod), nhện (wave), robot 4 chân
(trot), robot 2 chân, rết (thân theo vệt, wave), ấu trùng (thân co giãn `Squash`, chân mấu 1 khớp), cùng
kiến từ model nếu gán. Sân có vùng gồ ghề, đá, dốc 20°, bậc thang, tường cao 2.5 m. WASD di chuyển theo
camera, chuột phải xoay, Tab hoặc 1-9 đổi con, C bật leo (loài leo được), P tự chạy theo lộ trình.
Scene cần `BehaviourManager`, đã có sẵn trong scene mẫu.
