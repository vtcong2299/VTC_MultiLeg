# Changelog

Tất cả thay đổi đáng chú ý của VTC Multi-Leg Locomotion được ghi ở đây.
Định dạng theo [Keep a Changelog](https://keepachangelog.com/vi/1.1.0/),
đánh số theo [Semantic Versioning](https://semver.org/lang/vi/).

## [0.11.2] - 2026-12-14

### Changed
- Menu VTC > Multi-Leg nằm cùng nhóm tool dựng scene (cần VTC_Orther 1.10.1 trở lên để thấy đủ nhóm).

## [0.11.1] - 2026-12-11

### Fixed
- Sâu, rết (`ForwardOnly`) khoá camera, không input: kéo xoay camera liên tục thì thân chạy rồi dừng, giật liên
  tục. Trước đây sâu quay nhanh hơn camera, đuổi kịp trong vài frame là dừng (lệch dưới 8 độ), camera xoay tiếp thì
  lại bò. Giờ chỉ coi là quay xong khi đầu đúng hướng liên tục 0.25 giây, tốc độ lúc quay tỉ lệ góc lệch nên bò đều
  theo camera.
- Xoay camera một chút (10-20 độ) mà sâu bò thẳng thêm nguyên một thân: quãng duỗi giờ cộng dồn theo góc đã quay
  (120 độ mới dùng hết `StraightenDistance`) và dừng sớm khi thân đã thẳng. Đo trong demo: camera nhảy 20 độ bò
  0.19 m (trước 0.93 m).
- Xoay chậm thì quãng duỗi bị tiêu trong lúc còn đang quay nên thân dừng lại còn gập: duỗi chỉ chạy sau khi quay xong.

### Added
- `SegmentTrail.Bend(up)`: góc lệch giữa hướng đầu và đường từ đuôi tới đầu (0 = thân thẳng).
- `SurfaceMotor.Trail` (tự tìm `SegmentTrail` trong con, Creature Setup và demo tự gán) và `SurfaceMotor.IsAligning`.

## [0.11.0] - 2026-12-11

### Added
- `SurfaceMotor.AlignRadius` (mặc định 0.35): khi tự quay theo hướng camera không có input, sâu và rết rẽ với bán kính
  `TurnRadius` x `AlignRadius` nên gần như quay tại chỗ. Quay 180 độ trước đây lệch khoảng 0.6 m, giờ khoảng 0.2 m.
- Bò lùi cho sinh vật `ForwardOnly` (sâu, rết): khi đang khoá hướng camera mà input ngược hướng khoá, sinh vật bò
  lùi, đầu vẫn hướng về camera (vừa lùi vừa tấn công). `SurfaceMotor.ReverseSpeed` (mặc định 0.6 của `MoveSpeed`,
  0 = tắt) và `SurfaceMotor.IsReversing`.
- `SegmentTrail` khi đầu lùi thì đẩy các đốt ra sau thay vì gập thân lên đầu: mỗi khớp gập tối đa 25 độ, thân tự
  duỗi thẳng theo đầu, sóng co duỗi chạy ngược lại.

## [0.10.1] - 2026-12-11

### Fixed
- Sâu và rết ở chế độ khoá camera mặc định (`HeadLook`) chỉ ngoảnh đầu theo camera, thân đứng yên. Giờ sinh vật
  `ForwardOnly` ở `HeadLook` cũng bò vòng cho thân xoay dần theo camera (`CreatureCameraLock.LocksBody` và
  `MultiLegDemo`).

## [0.10.0] - 2026-12-11

### Fixed
- Sâu và rết không xoay người theo camera: ở chế độ thân xoay theo camera, đầu quay tại chỗ 180 độ còn các
  đốt vẫn nằm trên vệt cũ nên đầu bị vặn ngược về phía thân.

### Added
- `SurfaceMotor.ForwardOnly`: chỉ bò về phía đầu, rẽ theo vòng cung `TurnRadius` (góc quay mỗi giây giới hạn
  theo tốc độ chia bán kính). Khoá hướng mà không có input thì tự bò vòng (`alignCreep`) tới khi đầu đúng
  hướng, rồi bò thẳng thêm `StraightenDistance` cho thân duỗi theo. Ấn lùi thì quay đầu theo vòng chữ U.
- `CreaturePreset.forwardOnly`, bật cho Centipede và Larva. Demo và Creature Setup gán `TurnRadius` = 2 lần
  khoảng cách đốt, `StraightenDistance` = chiều dài thân.

## [0.9.1] - 2026-12-11

### Fixed
- Nhịp `Alternate` và `Wave`: khi rẽ gắt có lúc mọi chân cùng nhấc lên (6/6 chân kiến, 8/8 chân nhện). Chân bước ngoài lượt giờ lại theo luật hai chân kề nhau không bước cùng lúc và giới hạn số chân bước cùng lúc; chu kỳ nhịp dài hơn một chút để bớt bước vội.
- Tốc độ gợi ý theo loài quá cao (kiến 2.4 m/s, nhện 3.5 m/s, gấp 2 đến 2.7 lần demo cũ), làm chân bước dồn dập và thân lắc. Giờ khoảng 1.1 đến 1.2 tầm với mỗi giây (kiến 0.96 m/s, nhện 1.74 m/s), bằng demo cũ.

## [0.9.0] - 2026-12-11

### Added
- `CreatureKind` và `CreatureClassifier`: đoán loài (côn trùng, nhện, 4 chân, 2 chân, người, rết, sâu) theo số chân, số khớp, Humanoid Avatar và số đốt thân; mỗi loài có preset (nhịp bước, chỉ đặt chân, thân theo vệt, sóng, stance, leo tường, tốc độ gợi ý).
- `LocomotionProfile.ApplyPreset` và `LocomotionProfile.Create` đặt thông số bước theo loài.
- `SegmentTrail`: sóng `Squash` (mặc định) cho ấu trùng: đốt dồn lại thì phình ra, giãn ra thì thon lại, sóng chạy từ đuôi lên đầu.
- `BodyRigDetector.DetectSegments`: dò đốt thân theo tên `Seg_1`, `Segment2`, `Body_3`.
- `PlaceholderCreatureBuilder.BuildSegmented` (ấu trùng, rết) và placeholder `Quadruped`, `Biped`.
- Creature Setup: ô Loài, Dò thử đánh giá kiểu xương và cách di chuyển, nút Setup nhanh cho từng loài; setup được sâu không chân (`SurfaceMotor` + `SegmentTrail`); tự tạo `LocomotionProfile_<loài>.asset`.
- Demo: mỗi loài một con (kiến, nhện, robot 4 chân, robot 2 chân, rết, ấu trùng), phím 1-9 chọn con, hiện cách di chuyển của con đang chọn.

### Changed
- Placeholder kiến có 6 chân (trước là 8).

### Fixed
- Chân dài đứng gần thẳng (tư thế đứng xa hơn 0.9 tầm với) không tìm được chỗ đặt và bị coi là duỗi quá tầm; giới hạn giờ không thấp hơn tư thế đứng của chân đó.

## [0.8.0] - 2026-12-11

### Added
- Chân 1 khớp (sâu, rết): `LegChain` chỉ cần `upper` và `tip`, IK xoay xương gốc chĩa về điểm đặt chân. `LegRigDetector.DetectChains` nhận chuỗi 2 khớp.
- `SegmentTrail`: các đốt thân đi theo vệt của đầu, giữ khoảng cách và độ cao gốc của từng đốt, kèm sóng co duỗi khi bò (`Vertical` cho sâu, `Lateral` cho rắn, rết).
- `LegLocomotion.RestOnSegment`: điểm đứng của chân đi theo đốt thân chứa chân thay vì theo gốc.
- `LocomotionProfile.Gait`: `Free` (mặc định, như cũ), `Alternate` (hai nhóm chân chéo nhau luân phiên), `Wave` (từng chân nối nhau từ sau ra trước). `LegChain.gaitPhase` đặt tay pha của một chân.
- Chế độ chỉ đặt chân khi `Procedural` tắt: Animator lo dáng đi, bàn chân được nâng hạ theo mặt đất dưới nó, thân hạ xuống cho chân ở chỗ thấp nhất. Trước đây tắt `Procedural` làm bàn chân đứng yên một chỗ.
- `LegRigDetector.DetectHumanoid` và cách dò `Humanoid Avatar` trong Creature Setup cho người và robot 2 chân.

### Changed
- Tắt `LegLocomotion` trả xương chân và thân về bind pose; bật lại thì tự khởi tạo lại. `Initialize` gọi nhiều lần trả chân về bind pose trước khi đo.

## [0.7.1] - 2026-12-10

### Fixed
- Sinh ra lơ lửng trên terrain (ví dụ cao hơn mặt đất 0.5 m) làm chân trước và chân giữa co sát thân. `Ground Model` giờ đo khe hở từ đáy collider của gốc (`CharacterController`, `CapsuleCollider`, `SphereCollider`, `BoxCollider`), không raycast xuống đất lúc `Initialize`, nên độ cao lúc sinh không còn ảnh hưởng.
- Độ hụt mép (`EdgeDrop`) tính từ đáy collider thay vì tâm gốc.
- Chạy nhanh trên terrain gồ ghề, chân bị duỗi quá tầm (ở tốc độ 8: 9.6% -> 5.2% thời gian, bằng mức trên đất phẳng):
  - Điểm đặt chân chỉ nhận trong 0.9 tầm với, trước đây tới 1.0.
  - Xuống dốc, khi điểm đặt bị loại vì hụt mép, thử lại phía trong không giới hạn độ hụt trước khi dùng các tia leo tường.
  - Các tia leo tường kiểm tra tầm với trước khi nhận điểm đặt.
- Ở tốc độ cao, chân nhấc khỏi đất nhanh hơn ở đầu mỗi bước.

## [0.7.0] - 2026-12-09

### Changed
- Giá trị mặc định mới cho Creature Setup và khi tự thêm component, lấy theo player đã chỉnh tay:
  - `LegLocomotion`: `StanceWidth` 1 -> 1.4, `StanceLength` 1 -> 1.5, `ClimbWalls` tắt -> bật.
  - `BodySegments`: `maxLookYaw` 70 -> 55, `leanPerAcceleration` 18 -> 25, `spinLean` 4 -> 5, `maxBank` 16 -> 20.
  - `CreatureCameraLock`: `HeadLook` -> `BodyFollow`.
  - Creature Setup: Stance Length 1.5 (trước là tự tính), Leo tường bật, khoá camera `BodyFollow`.
- Component đã có trong scene và prefab giữ nguyên giá trị đang lưu.

## [0.6.3] - 2026-12-09

### Added
- `LocomotionProfile.IdleSettleSpeed` (mặc định 1.6): bước nhanh gấp bấy nhiêu lần khi xếp chân lúc dừng.

### Changed
- Dừng di chuyển thì chân xếp lại khoảng 0.3 đến 0.4 giây, trước đây khoảng 1.6 giây:
  - Mặc định `IdleSettleDelay` 0.25 -> 0.08 giây.
  - Nhận biết dừng theo vận tốc thật của từng frame, không chờ vận tốc làm mượt giảm dần.
  - Phần đặt chân đón trước tắt nhanh khi thân đứng yên.
  - Khi xếp chân, nhiều chân không kề nhau được bước cùng lúc, trước đây chỉ một chân mỗi lượt.

## [0.6.2] - 2026-12-09

### Added
- `LegLocomotion` ô `Ground Model` (mặc định bật): mũi chân trong bind pose cao hơn mặt đất dưới gốc thì
  hạ thân xuống cho chân chạm đất. Trước đây thân chỉ được hạ bù một phần, nên chân duỗi gần hết ngay
  cả khi đứng yên và không còn chỗ để bước.
- Mỗi chân giữ khoảng cách trước sau tối thiểu (0.2 tầm với) với chân kề cùng bên khi chọn chỗ đặt.

### Changed
- `StanceLength` giữ nguyên độ dang ngang của chân, chỉ dãn ít hơn khi quá tầm với. Trước đây nó thu chân
  sau vào sát bụng.
- Khi bay, chân giữ dáng đứng (nâng 0.15 tầm với), không co chụm dưới bụng.

### Fixed
- Chân bám lên tường hoặc khối cao (đang bật leo tường) làm độ cao lúc đứng bị học sai, sau đó player
  bị coi là đang bay dù đứng trên đất.

## [0.6.1] - 2026-12-09

### Fixed
- Chân không bước khi model đặt cao hơn gốc di chuyển (điểm đứng của chân cách mặt đất xa): bản 0.6.0
  luôn tưởng thân đang bay. Giờ package tự học độ cao lúc đứng trên đất và chỉ coi là bay khi thân cao
  hơn mức đó 0.35 tầm với.
- Chân co lên khi bay bị trễ lại phía sau hoặc phía trên thân khi rơi nhanh: chân treo giờ giữ theo toạ
  độ của thân.

## [0.6.0] - 2026-12-09

### Added
- `LegLocomotion.StanceLength`: dãn điểm đứng của chân theo chiều trước sau, để các chân cùng bên không
  chụm vào nhau khi chạy nhanh. Creature Setup tự tính giá trị này (ô Stance Length để 0).
- `LegLocomotion.ClimbWalls`: bật tắt việc chân bám tường ngay trên player. Có `SurfaceMotor` thì đọc
  và ghi `SurfaceMotor.ClimbWalls`. Creature Setup cho chọn Leo tường cả khi dùng controller có sẵn.
- `LegLocomotion.IsAirborne` và `ForceAirborne`: khi thân bay lên (nhảy, rơi), mọi chân nhấc lên, co dưới
  thân và bay theo thân. Lúc chạm đất, chân bước xuống ngay. Controller có sẵn hàm kiểm tra chạm đất thì
  gán `ForceAirborne = !isGrounded`.

### Changed
- Khi chạy nhanh, nhịp bước tăng theo tốc độ, độ dài bước giữ nguyên.
- Chân lệch đích xa vẫn tôn trọng luật hai chân kề nhau không bước cùng lúc. Chỉ chân sắp duỗi hết, bị
  gập hoặc vừa chạm đất mới được bỏ qua luật này.

### Fixed
- Chạy nhanh hơn khoảng 20 lần tầm với chân mỗi giây bị coi là dịch chuyển tức thời: chân ngừng đón
  trước, bị kéo duỗi thẳng và không đáp xuống.
- Chân đang nhấc bị kéo lê theo thân khi chạy nhanh hoặc sau khi nhảy.

## [0.5.0] - 2026-12-09

### Added
- `LocomotionProfile`: `MaxLead` (giới hạn đặt chân đón trước), `MaxFootSlope` (bỏ chỗ đặt chân quá
  dốc khi không leo), `EdgeDrop` (kéo chân vào trong khi đích rơi xuống dưới mép).
- `SurfaceMotor.WallProbeDistance` có thể đặt bằng code; Creature Setup đặt theo nửa chiều dài thân.

### Changed
- Mặc định `StepThreshold` 0.3 -> 0.4 và `StepLead` 0.8 -> 1: bước khi đi thẳng dài hơn khoảng 16%.
- Đích bước đón trước theo cả tốc độ xoay: xoay tại chỗ chân giữ dang rộng, không gập vào bụng.
- Chân lệch đích quá xa hoặc bị gập thì được ưu tiên bước, bỏ qua giới hạn số chân bước cùng lúc.

### Fixed
- Chân xuyên qua tường ở hành lang hẹp và góc phòng: đích bước bị bỏ nếu đường từ háng tới chân bị chắn.
- Chân đặt lên mặt bên của bậc hoặc xuống dưới mép: khi không leo, chỉ nhận mặt đủ phẳng và kéo chân
  vào phía trong mép.
- Thân trượt vào bức tường thứ hai ở góc phòng: chặn tường hai lượt.

## [0.4.0] - 2026-12-09

### Added
- `CreatureCameraLock`: ba kiểu khoá camera `HeadLook` (đầu nhìn theo camera), `BodyFollow` (thân xoay
  theo camera, vẫn đi ngang, đi lùi được), `Free` (không khoá, đầu nhìn theo hướng đi). Điều khiển
  `BodySegments` và `SurfaceMotor` nếu có; controller riêng của game đọc `LocksBody` và
  `FacingDirection` để xoay thân, gọi `SetMoveDirection` để đầu quay trước khi rẽ.
- Creature Setup gắn `CreatureCameraLock` và chọn kiểu khoá ban đầu.
- `CreatureKeyboardInput`: phím V đổi kiểu khoá camera.

### Changed
- `CreatureKeyboardInput` bỏ trường `body` và `headFollowsCamera`; hướng nhìn của đầu do
  `CreatureCameraLock` lo.

## [0.3.1] - 2026-12-09

### Added
- Creature Setup: chế độ dùng controller có sẵn (tự nhận `Rigidbody`, `CharacterController`,
  `NavMeshAgent`): chỉ gắn `LegLocomotion` và `BodySegments` lên gốc đang di chuyển, không tạo gốc bọc,
  không thêm `SurfaceMotor` và điều khiển WASD, bật Interpolate cho Rigidbody.
- Creature Setup sửa thẳng prefab asset và chạy được trong Prefab Mode.
- Creature Setup chọn tư thế gốc của chân (Bind Pose hoặc Animator), báo tốc độ tối đa gợi ý theo tầm
  với của chân.
- `LegLocomotion.PoseSource` và `LegLocomotion.ProfileAsset`.

### Fixed
- Creature Setup tự xoay phần model chứa đầu 180° khi đầu nằm phía -Z của gốc; trước đây gốc bọc lấy
  luôn góc quay của model nên xoay model trước khi Setup không có tác dụng.
- Chạy lại Setup không ghi đè chỉnh tay (danh sách chân, chỉnh riêng từng chân, tốc độ, profile, chuỗi
  đầu đuôi) trừ khi bật *Ghi đè cấu hình có sẵn*.
- Chạy lại Setup khi chọn model con không tạo thêm gốc lồng.
- Setup trong Prefab Mode không bọc gốc prefab và không tạo `BehaviourManager` trong prefab.
- Một lần Ctrl+Z hoàn tác cả bước tạo model trong scene.

## [0.3.0] - 2026-12-09

### Added
- Cửa sổ **VTC > Multi-Leg > Creature Setup**: chọn model, dò thử chân, đầu, đuôi rồi bấm Setup để tạo
  gốc rỗng, gắn `SurfaceMotor`, `LegLocomotion`, `BodySegments`, điều khiển WASD, điền mọi tham chiếu,
  tạo `BehaviourManager` nếu scene chưa có. Gộp thành một bước Undo. Mở thêm từ menu chuột phải của
  `LegLocomotion`.
- `CreatureKeyboardInput`: WASD theo hướng camera, C bật tắt leo tường, đầu nhìn theo camera. Nằm trong
  assembly `vtcong.multileg.input`, chỉ biên dịch khi project có Input System.

### Fixed
- Sample Demo đọc phím được khi project chỉ bật Input System mới.
- Sample Demo có lại trong package (`Samples~/Demo`), kèm model `ant_3` mà scene demo dùng.
- `SurfaceProbe` bỏ qua collider của chính sinh vật cả khi sinh vật nằm dưới một Rigidbody.

## [0.2.0] - 2026-12-09

### Added
- `LegLocomotion`: chân tự bước khi lệch quá ngưỡng, gần hết tầm với hoặc quá sát háng; dự đoán điểm
  đặt theo vận tốc, giới hạn trong tầm với; luật hàng xóm không cho hai chân kề nhau cùng bước; tự đặt
  lại chân khi đứng yên.
- Thân nâng hạ và nghiêng theo mặt phẳng các chân đang chạm; `BodyLean` nhận góc nghiêng từ ngoài.
- `StanceWidth` dãn điểm đặt chân sang hai bên so với bind pose.
- IK 2 đốt và 3 đốt giải theo công thức, có vùng duỗi mềm ở cuối tầm với.
- `SurfaceMotor`: di chuyển bám mặt bất kỳ, leo tường qua góc lõm và góc lồi; `SetFacing` /
  `ClearFacing` khoá hướng thân để đi ngang, đi lùi.
- `BodySegments`: chuỗi cổ-đầu nhìn theo một hướng có giới hạn góc, đuôi nhiều đốt kéo theo có độ trễ,
  thân nghiêng vào trong khi ôm cua hoặc xoay người.
- `LegRigDetector.Detect` dò chân theo tên từng bone; `DetectChains` dò theo bone gốc cho model đặt tên
  tuỳ ý, tự tạo mũi chân từ mesh skin, chọn gối gập ở khớp 2 hoặc khớp 3.
- `BodyRigDetector` dò chuỗi đầu và đuôi theo tên bone.
- `LocomotionProfile` chứa thông số bước và thân.
- `PlaceholderCreatureBuilder` dựng kiến và nhện bằng primitive.
- Gizmo trong Scene view: bone, điểm nghỉ, điểm đặt chân, tia dò, mặt phẳng chân, tầm với.
- Sample **Demo**: sân thử nhiều loại địa hình, ba kiểu khoá camera, nhận thêm một model có rig qua
  trường `modelPrefab`.
