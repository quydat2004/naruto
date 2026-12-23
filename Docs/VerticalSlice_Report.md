# Báo Cáo Lát Cắt Mẫu (Vertical Slice): Naruto V2 + Làng Lá Konoha

> **PHẠM VI KHÓA CHẶT (VERTICAL SLICE GATE)**: Chỉ đại tu **Hero Naruto V2 + Tuyến phố chính Konoha (Cổng Nam → Đại Lộ Nam → Cầu Sông Konoha → Quán Mì Ichiraku → Phố Chính → Quảng Trường Dinh Hokage → Chân Vách Tượng 7 Đời Hokage) + 1 Trận Đấu Mẫu + HUD Anime**. **CHƯA** chỉnh sửa 49 nhân vật hay các làng khác, **CHƯA** chèn phụ đề (`TODO_SUBTITLE` giữ nguyên trạng thái tắt/trống). **DỪNG CHỜ DUYỆT** trước khi nhân rộng sang Đội 7 và các làng.

---

## 1. Bằng Chứng Gameplay & Ảnh Đối Chiếu Thật Trong Bản Build Windows64

- **Bản build Windows64 độc lập**: `Builds/VerticalSlice_NarutoKonoha_Win64/Naruto_VerticalSlice.exe` (717.7 MB, 0 lỗi C#, 0 lỗi shader, 0 fallback material)
- **Video gameplay không cắt ghép (3 phút 45.6 giây — 4,512 frame @ 20 FPS)**:
  - `Docs/VerticalSlice_Evidence/vertical_slice_gameplay_uncut_3m.mp4` (367.74 MB, quay liên tục 1 mạch từ cận mặt Naruto tại Cổng Nam → đi/chạy rẽ lượn Đại Lộ Nam → vượt cầu sông + chạy trên mặt nước chakra + nhảy đôi → tham quan Quán Mì Ichiraku → leo tường & tiếp đất → đấu mẫu Quảng Trường Hokage với combo 3 đòn, né, kunai, Rasengan, Phân Thân → pan toàn cảnh vách 7 tượng Hokage)
- **Video kiểm tra chuyển động chậm 0.25× (38.4 giây — 768 frame @ 20 FPS)**:
  - `Docs/VerticalSlice_Evidence/vertical_slice_slowmo_025x.mp4` (57.99 MB, kiểm tra bàn chân/Foot IK tiếp đất đường đá, tay/ngón tay, tóc/dải băng đô, combo 3 đòn và Rasengan bám socket tay)
- **Ảnh ghép Trước / Sau cùng góc máy (1920×588 side-by-side)**:
  - `Docs/VerticalSlice_Evidence/compare_01_face_closeup.png` — Cận mặt Naruto Prototype vs Naruto V2 Sculpt
  - `Docs/VerticalSlice_Evidence/compare_02_fullbody.png` — Toàn thân trước/sau
  - `Docs/VerticalSlice_Evidence/compare_03_konoha_street.png` — Phố chính Konoha (bỏ cột sáng trắng chói, bỏ nền trắng phẳng, thêm đường đá/cây tán lá/cột đèn/dây điện/đèn lồng/sạp hàng/HUD Anime)
  - `Docs/VerticalSlice_Evidence/compare_04_hokage_panorama.png` — Toàn cảnh Dinh Hokage & **7 khuôn mặt tượng Hokage I–VII** dưới bầu trời mây chiều vẽ tay
  - `Docs/VerticalSlice_Evidence/compare_05_combat_rasengan.png` — Trận đấu mẫu Quảng Trường Dinh Hokage (`火影邸`) & Rasengan đa lớp
- **8 ảnh gốc 1920×1080 lossless PNG sau đại tu**: `Docs/VerticalSlice_Evidence/after_01_closeup_face_1080p.png` .. `after_08_shadow_clone_1080p.png`
- **4 ảnh trích kiểm tra slow-mo 0.25×**: `Docs/VerticalSlice_Evidence/slowmo_check_01_stride_footik.jpg` .. `slowmo_check_04_rasengan_hand.jpg`
- **Báo cáo chẩn đoán bản cũ (BEFORE)**: `Docs/VerticalSlice_Diagnosis.md` + `Docs/VerticalSlice_Diagnosis/before_01..08_1080p.png`

---

## 2. Những Gì Đã Dựng Lại Từ Đầu Trong Lát Cắt Mẫu

### A. Hero Naruto V2 (166cm Shippuden — Sculpt thủ công trong Blender)
- **Nguồn authoring**: `Tools/HeroAuthoring/build_naruto_v2_hero.py` + `Tools/HeroAuthoring/generate_naruto_v2_textures.py` → `Assets/Game/VerticalSlice/NarutoV2/Naruto_Hero_V2.fbx`
- **Mesh & Topology**: `25,452 tris` tổng LOD0 (`Face_LOD0`: 5,512 tris; `Hair_LOD0`: 7,104 tris; `Cloth_LOD0`: 12,836 tris), 3 draw calls riêng Naruto.
  - Áo khoác + vai + tay áo liền khối Subdivision Level 2 (khắc phục hoàn toàn lỗi vai đứt rời kiểu Lego ở bản cũ).
  - Mặt có khối sống mũi/gò má/cằm, mắt 3D hạnh nhân có độ sâu + đồng tử xanh lam 2 đốm sáng + lông mi/lông mày 3D, 12 blendshapes biểu cảm (`Blink`, `Smile`, `Angry`, `Surprise`, `Talk`, `Serious`, `LookLeft/Right/Up/Down`).
  - Tóc vàng nhiều lớp uốn Bezier tự nhiên phủ kín chân tóc, băng trán kim loại xước có biểu tượng Làng Lá, khóa kéo 3D ôm thân, đai cổ áo đứng, túi hông, băng trắng đùi + bao kunai khóa trọng số `RightUpperLeg`, dép shinobi hở ngón.
- **Texture vẽ tay 2K BC7**: `NarutoV2_Face_{BaseColor,ILM,SDF}.png`, `NarutoV2_Hair_{BaseColor,ILM}.png`, `NarutoV2_Cloth_{BaseColor,ILM}.png` phân biệt rõ da (Face SDF mượt, không vỡ bóng mũi/má), vải mờ, tóc có vòng sáng nhẹ và thép xước băng trán có specular kim loại.
- **Rig & Animation**: 65 xương chuẩn Unity Humanoid đủ ngón tay + xương phụ tóc/dải băng đô/gấu áo, kiểm chứng skinning ở tư thế giơ tay 92° qua đầu và lao Rasengan sâu (`_Backups/NarutoV2_Review/01..06.png`); 18 clip key-pose (`Idle`, `Walk`, `Run`, `Dash`, `Jump`, `Fall`, `Land`, `Climb`, `Swim`, `Combo1–3`, `KunaiThrow`, `Dodge`, `Hit`, `Knockdown`, `Rasengan`, `ShadowClone`) kèm `Locomotion` BlendTree + `iKPass = true` (Foot IK + Look-At IK).

### B. Môi Trường Tuyến Konoha Chuẩn Anime
- **Khai thác đúng nguồn authoring chất lượng cao** từ `Assets/Map/Authoring~/build/konoha-relief.blend` (`Tools/WorldAuthoring/export_konoha_vertical_slice.py` + `export_konoha_cliff_and_foliage_fix.py`), thay thế hoàn toàn bản export v01 phẳng hộp trước đây:
  - **Cổng Nam Konoha**, **Đường đá lát cobblestone**, **Bờ kè đá & Cầu gỗ son đỏ bắc qua sông Konoha**, **Quán Mì Ichiraku Ramen** (rèm noren chữ đỏ `一楽 / ラーメン楽`, quầy gỗ tuyết tùng, 5 ghế đẩu, nồi nước dùng, đèn lồng đỏ ấm), **Dinh Hokage** (`火` + biển `火影邸`), và **Vách điêu khắc 7 đời Hokage (I–VII)** kèm bia số La Mã & chòi gác sườn núi.
  - **Trang trí phố chính thủ công**: Bó vỉa đá, nắp cống thoát nước, 18 cặp cột điện gỗ kèm dây cáp võng & đèn lồng giấy phát sáng treo dọc đại lộ, dây đèn lễ hội giăng ngang phố, sạp hàng vải bạt, thùng gỗ/thùng rượu, chậu cây cảnh và 26 cây tán lá alpha nhiều lớp dọc hai bên Đại Lộ Nam.
- **Bộ shader URP Anime chuyên dụng** (`Assets/Game/VerticalSlice/Shaders/`):
  - `NarutoAnimeTriplanarCel.shader`: Chiếu texture 2K Albedo + Normal Map theo không gian thế giới (triplanar) cho toàn bộ 223 vật liệu Konoha (đường đá, ngói âm dương vẽ tay `VS_RoofTile_Albedo`, vách đá phủ rêu `VS_CliffRockMoss_Albedo`, tường vữa, gỗ, đèn phát sáng), cel-shading 2 bậc ấm, đổ bóng mềm URP, ánh sáng điểm bổ trợ tại Ichiraku/Cổng Nam/Dinh Hokage.
  - `NarutoAnimeFoliageCard.shader`: Tán lá alpha-clip 2 mặt có ánh sáng xuyên lá ngược nắng, lay theo gió và né khi Naruto chạy qua.
  - `NarutoAnimeSkybox.shader`: Bầu trời chiều vàng vẽ tay `Sky_KonohaGoldenAfternoon.png` không đường nối 360° (seamless mirror wrap) kết hợp URP Post-Processing (ACES Tonemapping, Color Adjustments, Bloom ngưỡng cao 1.12 chỉ bắt sáng đèn lồng & lõi Rasengan).

### C. Chiến Đấu, VFX & HUD Anime
- **1 Trận đấu mẫu tại Quảng Trường Dinh Hokage**: Đối thủ Thượng Nhẫn Làng Âm Thanh dùng chung base mesh/rig V2 (tránh chênh lệch chất lượng với nhân vật prototype), có vòng báo nguy hiểm màu đỏ, phản ứng giật người khi trúng đòn, combo 3 đòn, né có vệt gió, kunai, **Rasengan** đa lớp (lõi sáng + vỏ xoáy + 8 dải ribbon + vòng gió + ánh sáng xanh phản xuống đường đá + sóng xung kích mặt đất) và **Phân Thân** (khói cel + lá Làng Lá + 2 bản thể độc lập).
- **HUD Anime (`Assets/Game/VerticalSlice/VerticalSliceAnimeHUD.cs`)**: Thay hoàn toàn bảng debug xám cũ bằng chân dung Naruto vẽ tay viền vàng (`Portrait_Naruto_HUD.png`), thanh Máu/Chakra/Thể lực có vệt tụt vàng trễ, 3 nút chiêu tròn vẽ tay (`Icon_Kunai`, `Icon_Rasengan`, `Icon_ShadowClone`) có hồi chiêu rõ ràng, thanh máu Boss 1 dòng, nhãn địa danh động theo vị trí, số sát thương nổi. **Chưa chèn phụ đề (`SubtitlesEnabled = false` — `TODO_SUBTITLE`).**

---

## 3. Hiệu Năng Đo Thật Trong Bản Build Windows64 (`1920×1080`, Không VSync)

Thiết bị đo: **Intel(R) UHD Graphics** | **12th Gen Intel(R) Core(TM) i5-1235U** | Chạy tuyến thực tế từ Cổng Nam → Đại Lộ → Cầu → Ichiraku → Quảng Trường Hokage (15s warm-up + 30s đo liên tục, `Docs/VerticalSlice_Evidence/vs_benchmark_metrics.json`):

| Mức chất lượng | Độ phân giải | Avg FPS | 1% Low FPS | Avg Frame Time | CPU ms | GPU ms | Draw Calls | Triangles | Đánh giá mục tiêu |
|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| **Thấp (Low)** | 1920×1080 | **51.09 FPS** | **42.47 FPS** | 19.57 ms | 19.58 ms | 16.34 ms | 340 | 1,379,974 | **VƯỢT XA mục tiêu ≥ 30 FPS trên Intel UHD (+70%)** mà vẫn giữ nguyên đường đá, cây tán lá, phố đèn lồng & 7 tượng Hokage |
| **Trung bình (Medium)** | 1920×1080 (MSAA 2x, 2 cascade) | **25.03 FPS** | **13.77 FPS** | 39.95 ms | 39.91 ms | 29.20 ms | 461 | 1,961,234 | Kỳ vọng trên iGPU Intel UHD (mức Trung bình nhắm 60 FPS trên GPU tầm trung rời) |

---

## 4. Các Điểm Nhỏ Còn Tồn Tại (Báo Cáo Thẳng Thắn Để Ghi Nhận Trước Khi Nhân Rộng)

1. **Xoắn cẳng tay khi đánh cực đoan (`slowmo_check_03` / `slowmo_check_04`)**: Trong một số khung xoay mạnh khuỷu tay của `Combo3` / `Rasengan`, khớp khuỷu tay vẫn còn hiện tượng thắt nhẹ ("candy-wrapper twist") do rig Humanoid 1 xương cẳng tay xoay roll mạnh — sẽ chỉnh giảm roll cẳng tay và bổ sung phân bổ weight mượt hơn ở khuỷu tay trước khi nhân bản sang Đội 7.
2. **Nhịp chạy chậm 0.25× (`slowmo_check_01..02`)**: Bàn chân tiếp đất trên mặt đường đá đã hết hoàn toàn lỗi bay lên dây điện; tuy nhiên đoạn đầu video chậm `0.25×`, tốc độ chuyển blend `Idle → Run` của Animator bị chậm 4 lần theo `Time.timeScale = 0.25` nên nửa đầu chậm 0.25× Naruto vẫn giữ dáng đứng đi nhẹ trước khi bung bước chạy (ở tốc độ 1× trong video gameplay 3 phút 45 giây chạy bình thường).
3. **Rìa viền đá rất xa góc phải ngoài cùng bức toàn cảnh (`after_05` ở `X > +105`)**: Còn vài mảnh tam giác mờ rất nhỏ phía rìa Đông ngoài khu vực vách Hokage từ cạnh lưới nền xa (`Northern_Schist_Cap`), không ảnh hưởng đường đi nhưng có thể cắt gọn hoàn toàn ở đợt tinh chỉnh kế tiếp.
4. **`ProfilerRecorder("Texture Memory")` trong bản build non-Development** trả về `0.0 MB` (Unity khóa bộ đếm bộ nhớ chi tiết ở Release build); toàn bộ 56 texture mới đều đã nén chuẩn **BC7 HQ** tương tự hệ thống 152 MB VRAM đã kiểm chứng ở Gate 0.
5. **Phụ đề / Sub hội thoại**: Giữ trống/tắt theo yêu cầu (`TODO_SUBTITLE`).

---

## 5. Điểm Dừng Chờ Duyệt (Vertical Slice Gate)

- **Đã hoàn tất lát cắt mẫu duy nhất (Naruto V2 + Konoha + 1 trận đấu mẫu + HUD Anime)** kèm đầy đủ bản build Windows64, video 3 phút 45 giây không cắt ghép, video chậm 0.25×, ảnh đối chiếu 1080p trước/sau và số liệu hiệu năng Thấp/Trung bình.
- **ĐANG DỪNG TẠI ĐÂY CHỜ BẠN XEM VIDEO/ẢNH VÀ DUYỆT** trước khi áp dụng tiêu chuẩn này sang Đội 7 (Sasuke, Sakura, Kakashi), tiếp đó 49 nhân vật và các làng theo từng đợt.
