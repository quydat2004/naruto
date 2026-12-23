# Báo Cáo Rà Soát Nguyên Nhân Gốc Rễ TRƯỚC Khi Nâng Cấp (Baseline Audit & 0.25x Slow-Mo)

## 1. Dữ Liệu Nền Ghi Nhận Từ Bản Build Windows64 (`before_report.json`)
- **Video nền 1.0x:** `Docs/AnimVFX_Evidence/before_showcase_1x.mp4` (`164 frames`, `7.32 MB`)
- **Video quay chậm 0.25x:** `Docs/AnimVFX_Evidence/before_slowmo_025x.mp4` (`44 frames`, `3.19 MB`)
- **Phần cứng đo:** `Intel(R) UHD Graphics`, `1280×720`, mức chất lượng **Thấp (Low)**.

| Kịch bản nền TRƯỚC khi sửa | Avg FPS | 1% Low | CPU ms | GPU ms | Draw Calls | Triangles | Particles | VRAM |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Konoha Trung Tâm | `140.76` | `111.78` | `7.11` | `5.41` | `136` | `1,139,518` | `58` | `213.1 MB` |
| Rừng Chết (Forest) | `151.59` | `104.86` | `6.60` | `5.25` | `72` | `1,043,373` | `57` | `213.1 MB` |
| Mưa Làng Mưa (Rain_Ame) | `143.18` | `110.79` | `6.99` | `5.41` | `99` | `1,097,781` | `320` | `213.1 MB` |
| Sương Làng Sương Mù (Fog_Kiri) | `137.25` | `97.69` | `7.30` | `5.42` | `70` | `1,048,895` | `62` | `213.1 MB` |
| Chiến Đấu Đội 7 + Chiêu Cuối | `124.70` | `83.68` | `8.05` | `5.79` | `165` | `1,251,516` | `57` | `213.1 MB` |

---

## 2. Bảng Lỗi Chi Tiết Phân Tích Từ Video 0.25x & Codebase

| Hành động / Hệ thống | Biểu hiện lỗi ghi nhận trong bản BEFORE | Nguyên nhân gốc rễ (Root Cause) | Phương án sửa tận gốc |
|---|---|---|---|
| **Kết thúc chiêu / Combo / Né** | Nhân vật đóng băng về tư thế **T-pose** sau khi clip không lặp chạy hết (`before_05`, `before_07`, `before_08`) | `AnimatorController` chỉ tạo 18 state rời, **không có Exit Transition** tự chuyển mượt về `Locomotion/Idle` | Dựng lại `AnimatorController` có **Locomotion Blend Tree** làm state mặc định + `ExitTime` transition mềm từ mọi đòn đánh/chiêu về Blend Tree |
| **Đi / Chạy / Dừng / Rẽ** | **Trượt chân rõ ở 0.25x**, tăng tốc tức thì `0→9.2 m/s`, xoay cứng như tượng trên đĩa, không nghiêng thân | Chuyển trạng thái cứng 3 nấc (`Idle/Walk/Run`), không khớp `animator.speed` với bước chân thật, không có Foot IK (`iKPass = false`), không có tăng/giảm tốc quán tính | Thêm Blend Tree mượt theo tốc độ, khớp `animator.speed` với vận tốc ngang thật, bật **Humanoid Foot IK + Pelvis Drop**, thêm gia tốc/phanh, nghiêng thân theo góc rẽ & bước xoay hông→ngực→đầu |
| **Đứng yên (Idle) & Biểu cảm** | Đứng lặp 1 kiểu đơn điệu, đầu/mắt không nhìn mục tiêu/NPC, không đổi dáng khi bị thương/trời mưa | Chưa có lớp procedural breathing, chưa có Look-At IK và trạng thái Idle theo ngữ cảnh | Thêm `ShinobiAnimationRigController`: Look-At IK theo hướng nhìn/NPC/địch, Idle ngữ cảnh (đứng lâu/chiến đấu/máu thấp/mưa-lạnh), mở hàm/mắt giận đúng nhịp hét chiêu |
| **Tóc, Dây Băng Trán & Vạt Áo** | Tóc & dây băng trán đứng cứng theo clip cố định, không phản hồi quán tính nhảy/rẽ/gió | 65-bone rig đã có sẵn xương phụ (`HairCrown`, `Left/RightSideHair`, `HeadbandTailL/R`, `JacketHem*`) nhưng **chưa có lò xo vật lý runtime** | Viết `ShinobiSecondaryMotion.cs` mô phỏng lò xo giảm chấn theo gia tốc, lực ly tâm khi rẽ, lực kéo rơi & gió vùng, có giới hạn góc cấm xuyên mặt |
| **Combo 3 đòn & Chiến đấu** | Sát thương nổ ngay **Frame 0** khi bấm phím, không có anticipation/hitstop/vệt chém/tia lửa/số sát thương bay/input buffer | `CombatController` gọi `DealAreaDamage` ngay lập tức, thiếu pha đòn đánh, thiếu bộ đệm nút, thiếu trail & hitstop | Nâng cấp `CombatController` với **Anticipation → Active Strike → Impact → Recovery**, Input Buffer `0.22s`, Dodge-Cancel, Hitstop `45–95ms`, vệt chém anime `NarutoAnimeSlashTrail`, số sát thương bay nổi, slow-mo cực ngắn khi né/parry hoàn hảo |
| **VFX Chiêu Đội 7 & Phân Thân** | Tạo `Primitive Sphere/Cylinder` + `Destroy` mỗi lần dùng (tạo rác GC); Healing Sphere cháy trắng che Sakura (`before_07`); Phân Thân bị nhân bản cả quả cầu Rasengan & đứng cứng đồng pha (`before_05/06`) | Thiếu thư viện VFX nhiều lớp, thiếu Shader VFX mềm không cháy sáng, thiếu Object Pooling, `Instantiate(gameObject)` sao chép luôn vật thể VFX con | Xây `AnimeVFXLibrary` + `AnimeVFXPool` (12 hệ nguyên tố, 0 GC, cắt xa/LOD theo Low/Med/High), 3 Shader VFX mới, decal nứt đất + mảnh đá + cánh hoa Sakura, khói nhiều lớp + lá bay + phân thân lệch pha độc lập |
| **Môi trường & HUD** | Cỏ không rẽ khi nhân vật chạy qua; đường Konoha hơi chói trắng; thanh máu giật cứng không trễ mượt | `NarutoWorldCel` chưa nhận vị trí nhân vật; HUD cập nhật `fillAmount` trực tiếp không nội suy | Bổ sung `_PlayerWorldPos` rẽ cỏ trong `NarutoWorldCel.shader`, thêm hạt lá/đom đóm/giọt mưa bắn/gợn nước chân, thanh HP có vệt vàng tụt trễ mượt + số sát thương bay |
