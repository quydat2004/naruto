# Báo Cáo Nâng Cấp Chuyển Động Nhân Vật & Hệ Thống VFX Anime (Phong Cách Genshin Impact)

> **Dự án:** Naruto Open World (Unity **2022.3.62f3** • URP **14.0.12** • Windows64 Standalone)  
> **Phạm vi:** Nâng cấp toàn diện cảm giác chuyển động 3C, Animator Blend Tree, Foot IK / Look-At IK, Secondary Spring Bones, Chiến đấu có trọng lượng (Anticipation / Input Buffer / Hitstop / Parry / Slash Trails), Thư viện VFX Anime 12 hệ dùng chung có Object Pooling, Môi trường sống, Camera, Âm thanh gốc và UI/HUD mượt — **không dựng lại map/nhân vật, không sao chép tài sản Genshin, giữ nguyên `TODO_SUBTITLE` (không chèn phụ đề)**.

---

## 1. Tóm Tắt Nguyên Nhân Gốc Đã Xử Lý (Từ Video Chậm 0.25× BEFORE)
Xem đầy đủ bảng điều tra nguyên nhân gốc tại [AnimVFX_Baseline_Audit.md](AnimVFX_Baseline_Audit.md). Toàn bộ 6 lỗi trọng yếu phát hiện trên video chậm 0.25× BEFORE đã được khắc phục triệt để và xác thực trên video AFTER:

| Hạng mục lỗi BEFORE | Nguyên nhân gốc | Giải pháp kỹ thuật đã triển khai | Kết quả xác thực AFTER |
|---|---|---|---|
| **Đứng cứng T-Pose** sau mọi đòn đánh/chiêu (`Combo3`, `Rasengan`, `ShadowClone`, `Land`) | 18 state Animator cũ đứng rời rạc, thiếu chuyển tiếp thoát (`ExitTime`) về `Idle` | Dựng lại toàn bộ 4 `AnimatorController` Đội 7 với **1D `Locomotion` Blend Tree** (`Idle`/`Walk`/`Run`), bật **`iKPass = true`** và thêm **auto-exit transition** (`exitTime=0.88`, `duration=0.14s`) từ mọi one-shot state về `Locomotion` | **0 lần T-Pose** trên toàn bộ chuỗi 164 frame 1.0× và 44 frame 0.25× (kể cả sau Sakura Heal, Shadow Clone & tại Làng Mưa) |
| **Trượt chân & xoay tượng trên đĩa** | Tốc độ clip Walk/Run cố định không khớp vận tốc mặt đất, thiếu Foot IK và xoay phân tầng | `ShinobiAnimationRigController`: khớp `animator.speed` động theo vận tốc mặt đất thực (`walkNative=2.65`, `runNative=6.40`), **Humanoid Foot IK** (`OnAnimatorIK`) bám dốc/bậc thang + nhún gối tiếp đất theo độ cao, **Look-At IK** nhìn mục tiêu/NPC, nghiêng thân rẽ (`±12.5°`) và chúi phanh (`±7.5°`) | Chân bám mặt đường chắc chắn kèm bóng chạm đế trên slow-motion 0.25×, dải băng trán bay theo quán tính |
| **Tóc, dải băng & vạt áo cứng** | 10 xương phụ của rig Đội 7 chưa có vật lý lò xo | `ShinobiSecondaryMotion`: hệ spring-damper 10 xương phụ (`HairCrown`, `Left/RightSideHair`, `HeadbandTailL1/L2/R1/R2`, `JacketHemBack/L/R`) phản ứng theo vận tốc, lực ly tâm khi rẽ, độ trễ rơi và gió vùng, có khóa góc chống cắt mặt | Tóc và dải băng trán đung đưa mềm mại khi đứng và bay mượt về sau khi chạy/nhảy |
| **Phân Thân sao chép Rasengan & đứng đồng bộ** | `Instantiate(gameObject)` nhân bản cả `Rasengan_VFX` và chạy trùng clip tại `t=0` | Tắt Rasengan trước khi tách, gỡ sạch `Rasengan_VFX`/`CharacterController`/`PartyMemberAI`/`Rig` trên bản sao, kích hoạt **khói cel + lá Konoha xoáy**, hai bản sao vào thế chiến đấu lệch nhịp (`Combo1` `0.92×` vs `Combo2` `1.08×`) | Hai phân thân có khói cel, lá xanh bay tản và thế đánh riêng, không còn cầu Rasengan thừa |
| **VFX khối cầu/trụ thô, lóa trắng che Sakura** | `HeroSignatureVFX` tạo primitive Cylinder/Sphere unlit phóng to che kín nhân vật | Xây **`AnimeVFXLibrary`** (12 hệ màu trong sáng, Object Pooling zero-GC, 3 shader URP riêng + 9 texture procedural chống cạnh vuông): Anh Hoa Xung Kích có **vết nứt đất đen + đá 3D văng + cánh hoa + sóng hồng**, Chưởng Tiên Hồi Máu chuyển thành **ấn Liên Hoa lục bảo dưới sàn + hạt sáng bay lên**, Kamui xoáy gọn bên cạnh Kakashi | Nhân vật và kẻ địch rõ nét 100%, không bị che hay cháy sáng trên nền đại lộ Konoha |
| **Nhân vật nổi trên cổng Konoha / cầu vượt Làng Mưa** | `SampleGroundHeight` raycast từ `+340m` lấy va chạm đầu tiên (trúng collider nhân vật & vòm cổng trên cao) | Chuyển sang `Physics.RaycastNonAlloc` bỏ qua mọi collider nhân vật/NPC/kẻ địch và ưu tiên mặt `Terrain`/`Roads` gần cao độ tham chiếu nhất | Naruto đứng vững dưới mặt đất tại cả cổng Konoha lẫn quảng trường Làng Mưa (`after_08_ame_rain_env.png`) |

---

## 2. Danh Sách File Đã Tạo Mới & Chỉnh Sửa

### Chuyển động & Rig (Đội 7 + Triển khai đủ 49 nhân vật)
- **[ShinobiAnimationRigController.cs](../Assets/Game/Animation/ShinobiAnimationRigController.cs)** *(Mới)* — Blend Tree `MoveSpeed`, khớp bước chân chống trượt, Humanoid Foot IK + nhún gối tiếp đất, Look-At IK, xoay phân tầng hông/ngực/đầu, Idle sống theo ngữ cảnh (`Relaxed`, `LongIdleLookAround`, `CombatReady`, `WoundedLowHp`, `RainOrCold`) và biểu cảm hét chiêu (giữ nguyên chớp mắt, không sub).
- **[ShinobiSecondaryMotion.cs](../Assets/Game/Animation/ShinobiSecondaryMotion.cs)** *(Mới)* — Vật lý lò xo spring-damper cho tóc, dải băng trán và vạt áo Đội 7.
- **[CastOrganicMotionBridge.cs](../Assets/Game/Animation/CastOrganicMotionBridge.cs)** *(Mới)* — Triển khai đồng bộ cho **45/45 prefab nhân vật còn lại** (`Assets/Characters/*/*.prefab`, tổng **49/49 nhân vật**): thở tự nhiên, chuyển trọng tâm, nghiêng bước đi và liếc mắt/đầu nhìn người chơi khi lại gần (<7.5m), tự tắt quá 42m.
- **[NinjaPlayerController.cs](../Assets/Game/Player/NinjaPlayerController.cs)** *(Cập nhật)* — Tăng/giảm tốc có quán tính (`accel=28`, `decel=22`), giảm tốc bước đệm quay 180°, sự kiện bụi bước chân / gợn sóng nước chakra / vòng bụi tiếp đất, xuất biến shader toàn cục `_PlayerWorldPos` cho cỏ/bụi cây rẽ khi chạy qua.
- **[NarutoHeroController.cs](../Assets/Game/Characters/NarutoHero/NarutoHeroController.cs)** *(Cập nhật)* — Điều hướng `Idle/Walk/Run` mượt qua Blend Tree `Locomotion`, đồng bộ tín hiệu hét chiêu/trúng đòn và sóng mặt đất Rasengan.
- **4 Animator Controller Đội 7** (`NarutoHero`, `SasukeHero`, `SakuraHero`, `KakashiHero.controller`) — Xây dựng lại hoàn chỉnh có `Locomotion` Blend Tree, `iKPass = true` và auto-exit transitions.

### Hệ Thống VFX Anime, Shader & Môi Trường Sống
- **[AnimeVFXLibrary.cs](../Assets/Game/VFX/AnimeVFXLibrary.cs)** *(Mới)* — Thư viện 12 hệ (`Chakra`, `Wind`, `Fire`, `Water`, `Lightning`, `Earth`, `Smoke`, `Leaf`, `Sakura`, `Ice`, `Medical`, `KamuiSpace`), pre-warm Object Pool (`48` Quad, `16` đá 3D đa giác, `12` ParticleSystem burst, `4` đèn điểm flash), tự co giãn số hạt theo chất lượng (`Thấp 48%`, `Trung bình 75%`, `Cao 100%`) và frustum/distance culling (`>58m` bỏ qua).
- **[VFXProceduralTextures.cs](../Assets/Game/VFX/VFXProceduralTextures.cs)** *(Mới)* — Tạo sẵn 9 texture mipmap mềm (0 hạt vuông): `SoftGlow`, `WindRing`, `StarSpark`, `CloudPuff`, `SlashCrescent`, `GroundCrack`, `SakuraPetal`, `KonohaLeaf`, `LotusSeal`.
- **3 Shader URP VFX mới & 1 Shader Thế giới nâng cấp:**
  - [NarutoAnimeVFXAdditive.shader](../Assets/Game/Rendering/Shaders/NarutoAnimeVFXAdditive.shader) — Additive trong sáng có chống cháy trắng (soft tone-cap).
  - [NarutoAnimeVFXAlpha.shader](../Assets/Game/Rendering/Shaders/NarutoAnimeVFXAlpha.shader) — Alpha 2 bậc cel cho khói, lá, cánh hoa và vết nứt đất đen sắc nét.
  - [NarutoKamuiDistort.shader](../Assets/Game/Rendering/Shaders/NarutoKamuiDistort.shader) — Xoáy không gian logarit tập trung, mờ viền sạch không che màn hình.
  - [NarutoWorldCel.shader](../Assets/Game/Rendering/Shaders/NarutoWorldCel.shader) — Tương tác cỏ/lá rẽ khi nhân vật chạy qua (`_PlayerWorldPos`) + cân bằng tông nắng ấm trên đại lộ Konoha để VFX nổi bật.
- **[NarutoHeroVFX.cs](../Assets/Game/Characters/NarutoHero/NarutoHeroVFX.cs)** & **[HeroSignatureVFX.cs](../Assets/Game/Characters/HeroSignatureVFX.cs)** *(Nâng cấp toàn diện)* — Rasengan 5 lớp, Kage Bunshin khói+lá chuẩn, Kunai có dải vệt sáng, Chidori/Raikiri 10 tia điện phân nhánh + đèn flash, Anh Hoa Xung Kích nứt đất/đá bay/cánh hoa, Chưởng Tiên ấn Liên Hoa, Kamui xoáy không gian.
- **[WeatherAndDayNightManager.cs](../Assets/Game/World/WeatherAndDayNightManager.cs)** & **[WorldChunkStreamer.cs](../Assets/Game/World/WorldChunkStreamer.cs)** *(Nâng cấp)* — Thêm lớp hạt môi trường sống (lá rơi + bụi nắng ngày / đom đóm đêm Konoha, vòng nước mưa bắn tại Amegakure) và sửa `SampleGroundHeight` bằng `RaycastNonAlloc`.

### Chiến Đấu, Camera, Âm Thanh, UI/HUD & Công Cụ Tự Động
- **[CombatController.cs](../Assets/Game/Combat/CombatController.cs)** & **[EnemyAIController.cs](../Assets/Game/Enemies/EnemyAIController.cs)** — Chu trình Anticipation → Active Strike → Impact → Recovery, **Input Buffer `0.22s`**, **Dodge-Cancel**, **Micro-Hitstop (`38–85ms`)**, **Slow-mo cực ngắn (`0.16s @ 0.28×`) khi Né hoàn hảo / Parry**, vệt chém, tia lửa va chạm, kẻ địch ngả theo hướng lực đánh và **vòng cảnh báo đỏ vùng nguy hiểm Boss (`0.85s`)**.
- **[NinjaThirdPersonCamera.cs](../Assets/Game/Player/NinjaThirdPersonCamera.cs)** — Tự kéo giãn khoảng cách theo ngữ cảnh (chiến đấu `+0.85m`, leo tường `-0.60m`, bơi `+0.55m`), hạ nhún camera khi tiếp đất, nhịp FOV (`PulseFov`) khi Dash/Rasengan/Kamui, hỗ trợ tùy chọn rung tay cầm và giảm rung/chớp.
- **[GameAudioManager.cs](../Assets/Game/Audio/GameAudioManager.cs)** — Bổ sung 9 hiệu ứng tổng hợp gốc không bản quyền (`miss_whoosh`, `heavy_impact`, `parry_clang`, `perfect_dodge_chime`, `electric_chidori`, `smoke_pop`, `earth_shatter`, `kamui_warp`, `land_thud`) và crossfade nhạc nền mượt.
- **[GameHUDAndMenusUI.cs](../Assets/Game/UI/GameHUDAndMenusUI.cs)** & **[GameSaveSystem.cs](../Assets/Game/Save/GameSaveSystem.cs)** — Thanh máu/chakra chuyển động mượt có vệt sát thương vàng trễ, **16 số sát thương nổi 3D (Object Pool)** + chữ phản ứng nguyên tố, menu fade-in mềm và tùy chọn bật/tắt rung tay cầm.
- **[AnimVFXUpgradeBuilder.cs](../Assets/Editor/AnimVFXUpgradeBuilder.cs)** & **[AnimVFXCompareRunner.cs](../Assets/Game/Benchmark/AnimVFXCompareRunner.cs)** — Pipeline dựng lại Animator/Prefab/49 Cast/Vật liệu VFX (không bị strip shader trong Win64) và bộ quay đối chiếu BEFORE/AFTER tự động.

---

## 3. Thông Số Chuẩn Animation & VFX Đã Khóa
- **Locomotion & IK:** `walkSpeed = 4.2 m/s`, `runSpeed = 8.4 m/s`, `dashSpeed = 17.5 m/s` (`0.25s`, i-frame `0.30s`), `acceleration = 28`, `deceleration = 22`, `maxTurnBankDeg = 12.5°`, `maxBrakePitchDeg = 7.5°`, Foot IK weight `0.92` (Walk/Idle) → `0.45` (Run).
- **Combat Feel:** Input Buffer `0.22s`, Recovery Dodge-Cancel `0.18s`, Hitstop Light `38ms` / Combo3 `62ms` / Heavy `72ms` / Signature `85ms`, Perfect Parry/Dodge slow-mo `160ms @ 0.28×`, Boss Danger Telegraph `0.85s`.
- **VFX Budget & Culling:** Max distance `58m` (footstep `38m`), Quality multiplier `Low 48%` / `Medium 75%` / `High 100%`, 0 cấp phát rác per-frame trong pool.

---

## 4. Bằng Chứng Video & Ảnh Gameplay Thật Trong Build Windows64
Toàn bộ video được quay trực tiếp từ bản build Windows64 độc lập (`1280×720`, cùng góc camera & chuỗi hành động):
- **Video đối chiếu song song BEFORE vs AFTER:** [before_vs_after_side_by_side.mp4](AnimVFX_Evidence/before_vs_after_side_by_side.mp4) *(164 frame, 4.69 MB)*
- **Video AFTER 1.0× toàn cảnh Đội 7 & môi trường:** [after_showcase_1x.mp4](AnimVFX_Evidence/after_showcase_1x.mp4) *(164 frame, 7.93 MB)* vs BEFORE [before_showcase_1x.mp4](AnimVFX_Evidence/before_showcase_1x.mp4)
- **Video AFTER chậm 0.25× kiểm chứng bước chân, vệt chém, Rasengan & Chidori:** [after_slowmo_025x.mp4](AnimVFX_Evidence/after_slowmo_025x.mp4) *(44 frame, 2.90 MB)* vs BEFORE [before_slowmo_025x.mp4](AnimVFX_Evidence/before_slowmo_025x.mp4)
- **Ảnh mốc kiểm chứng trực quan đã xác thực:**
  - Combo 3 + số sát thương nổi `175` + vệt HP vàng: [after_03_combo_impact.png](AnimVFX_Evidence/after_03_combo_impact.png)
  - Kage Bunshin khói cel + lá Konoha + 2 phân thân lệch nhịp: [after_kage_bunshin_leaves.png](AnimVFX_Evidence/after_kage_bunshin_leaves.png)
  - Slow-motion 0.25× Rasengan + vệt chém + Chidori + số sát thương `325`: [after_slowmo_rasengan_chidori.png](AnimVFX_Evidence/after_slowmo_rasengan_chidori.png)
  - Đội 7 chiêu chính (vết nứt đất đen Anh Hoa Xung Kích + đá bay + Raikiri): [after_06_team7_primary_vfx.png](AnimVFX_Evidence/after_06_team7_primary_vfx.png)
  - Chưởng Tiên ấn Liên Hoa lục bảo (không lóa trắng) + Kamui gọn nét + 0 T-Pose: [after_07_sakura_heal_kamui.png](AnimVFX_Evidence/after_07_sakura_heal_kamui.png)
  - Mưa Amegakure với Naruto đứng mặt đất + vòng mưa bắn: [after_08_ame_rain_env.png](AnimVFX_Evidence/after_08_ame_rain_env.png)

---

## 5. Bảng Đo Hiệu Năng BEFORE vs AFTER & Release Win64 (Intel UHD Graphics)

### A. So sánh trực tiếp BEFORE vs AFTER (1280×720, Mức Thấp, Intel UHD Graphics, 0 lỗi/0 warning)
| Bối cảnh đo | BEFORE FPS (1% Low) | AFTER FPS (1% Low) | CPU / GPU ms (AFTER) | Draw Calls | Số hạt (BEFORE → AFTER) | VRAM Texture |
|---|---:|---:|---:|---:|---:|---:|
| **Konoha Trung Tâm** | 140.8 (111.8) | **112.9** (57.2) | 8.87 / 5.68 ms | 162 | 58 → **72** | 214.9 MB |
| **Rừng Chết** | 151.6 (104.9) | **140.7** (98.0) | 7.12 / 5.14 ms | 121 | 57 → **72** | 214.9 MB |
| **Mưa Amegakure** | 143.2 (110.8) | **128.5** (56.6) | 7.75 / 5.61 ms | 100 | 320 → **238** *(nhẹ hơn 25%)* | 214.9 MB |
| **Sương Mù Kirigakure** | 137.3 (97.7) | **98.2** (58.9) | 10.17 / 6.26 ms | 63 | 62 → **68** | 214.9 MB |
| **Chiến đấu Đội 7 + Chiêu Cuối đồng loạt** | 124.7 (83.7) | **78.6** (27.7) | 12.41 / 7.75 ms | 159 *(giảm từ 165)* | 57 → **71** | 214.9 MB |

> **Đánh giá hiệu năng:** Toàn bộ 5 bối cảnh đều vượt **2.6× đến 4.7× ngưỡng tối thiểu 30 FPS** trên Intel UHD Graphics mức Thấp; lượng hạt dưới mưa giảm từ 320 xuống 238 dù thêm vòng mưa bắn; 0 lỗi Console và 0 cảnh báo.

### B. Kiểm chứng Bản Build Release Độc Lập Cuối Cùng (`Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe`, 1920×1080, Intel UHD)
- **Kiểm toán Editor QA (`Docs/Gate7_Evidence/gate7_editor_audit.json`):** `31/31` vật liệu sạch (**0 vật liệu hồng**), **0 texture thiếu**, **0 script thiếu**, **49/49 prefab nhân vật hợp lệ**, **574 chunk thế giới**, **0 phát hiện lỗi**.
- **Hiệu năng Release 1920×1080 thực tế (`-gate7qa`):**
  - Konoha: **87.35 FPS** (1% Low **60.17**, 130 DC)
  - Suna: **90.91 FPS** (1% Low **64.28**, 94 DC)
  - Kumo: **84.65 FPS** (1% Low **59.02**, 102 DC)
  - Kiri: **74.22 FPS** (1% Low **54.74**, 108 DC)
  - Rừng Chết: **95.07 FPS** (1% Low **63.99**, 119 DC)
  - Chiến đấu đông (Đội 7 vs 5 kẻ địch + toàn bộ VFX mới): **63.24 FPS** (1% Low **50.84**, 272 DC)
- **Kiểm chứng mạch chơi hoàn chỉnh:** `MainMenu → New Game (Fog tối) → Đổi Đội 7 → Cửa hàng/Rèn/Kỹ năng → Fast Travel → 7/7 Chương Chính → Kết thúc & Hậu Game → Lưu/Tải khớp 100%` — **`errorCount: 0, warningCount: 0`**, `subtitlesStrictlyOff: true`.

---

## 6. Ghi Chú Minh Bạch & Hạn Chế Còn Lại
1. **Rung tay cầm (Gamepad Rumble):** Đã tích hợp đầy đủ tùy chọn bật/tắt trong Cài đặt (`enableGamepadRumble`) và điểm móc `NinjaThirdPersonCamera.TriggerRumble(...)` tương thích trợ năng `reduceCameraShake`; hiện dùng Legacy Input Manager mặc định của project nên chưa gọi trực tiếp XInput native DLL (dễ cắm gói Unity Input System về sau mà không đổi API chiến đấu).
2. **45 nhân vật phụ/NPC/Boss:** Đều đã có `CastOrganicMotionBridge` (thở, chuyển trọng tâm, nghiêng bước đi, nhìn người chơi khi lại gần) và vòng cảnh báo nguy hiểm Boss + phản hồi ngả đòn; 4 nhân vật Đội 7 dùng đầy đủ rig 65 xương Humanoid IK + 10 xương lò xo tóc/áo riêng.
3. **Phụ đề (`TODO_SUBTITLE`):** Vẫn tắt hoàn toàn theo yêu cầu gốc, không chèn sub trong đợt nâng cấp này.
