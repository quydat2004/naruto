# Đánh Giá Tổng Thể Game Naruto Open World Theo Tiêu Chuẩn Genshin Impact

**Ngày đánh giá:** 2026-12-29  
**Đối tượng đánh giá:** Toàn bộ dự án gồm bản phát hành **Unity URP Win64** (`Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe` / scene `VerticalSlice_KonohaNaruto.unity`), các hệ thống trong nhánh `OpenWorld_Shinobi`, pipeline **Blender 5.2.3 LTS**, và bản **Three.js 0.188** (`Tools/ThreeLookDev/`).  
**Hệ quy chiếu:** **Genshin Impact (HoYoverse — 10/10 chuẩn thương mại AAA Anime Open-World Action RPG)**.

---

## 1. Kết Luận Nhanh (Executive Verdict)

> **Tổng điểm quy đổi theo chuẩn Genshin Impact: `5.4 / 10`**  
> *(Xếp loại thực tế: **Strong Playable Vertical Slice / Nền tảng AA giàu tiềm năng** — vượt xa mức prototype/fan-game thông thường vốn chỉ đạt `2.5–4.0/10`, nhưng vẫn còn khoảng cách rõ rệt về **chiều sâu nội dung, vòng lặp RPG, lồng tiếng/cốt truyện, mật độ thế giới mở và tối ưu 60 FPS** để đạt cảm giác "cuốn hút như Genshin Impact".)*

### Ba điểm sáng đáng giá nhất hiện tại
1. **Bộ nền 3C & Cảm giác chuyển động vượt mong đợi (`7.0/10`):** Đi/chạy/tăng tốc, nhảy kép, leo tường, **đi trên mặt nước bằng Chakra**, khóa mục tiêu, đỡ/phản đòn (Parry) kèm kiểm thử định lượng khắt khe (trượt chân giảm từ `46.35 mm → 0.75 mm`, độ lệch hướng khóa mục tiêu `179.89° → 4.13°`, tầm vươn đòn khớp khung xét sát thương `0.67–0.78 m`).
2. **Thẩm mỹ Giao diện & Bầu không khí 6 Đại Nhẫn Thôn (`6.5–7.2/10`):** Màn hình menu 3D nhìn thẳng Vách Đá 7 Đời Hokage, HUD tối giản thanh lịch, bản đồ dịch chuyển 6 làng (`Konoha`, `Suna`, `Kiri`, `Kumo`, `Iwa`, `Ame`) kèm chuyển đổi khí hậu/mưa/bão cát/nước có viền bọt depth-based (Unity) và Đêm Hội Đèn Lồng + 6 đồng đội biểu tượng (Three.js).
3. **Kỷ luật kỹ thuật & QA tự động hiếm thấy ở dự án cá nhân:** 141/141 kiểm tra Win64 pass (`Logs/VillageRelease`), hệ thống save nguyên tử `.bak` + SHA-256, Playwright 0 lỗi console.

### Ba nút thắt lớn nhất ngăn game đạt chuẩn Genshin (`8.0+/10`)
1. **Thiếu "linh hồn RPG" trong bản chơi thực tế (Cốt truyện `3.0/10`, Tiến trình `3.8/10`):** Chưa có chuỗi nhiệm vụ dẫn dắt, chưa bật phụ đề/lồng tiếng (`TODO_SUBTITLE`), chưa có vòng lặp rương/giải đố/nâng cấp Nhẫn Thuật/trang bị khiến người chơi dễ hết việc làm sau 10–15 phút dạo ngắm cảnh.
2. **Phân mảnh thành 3 nhánh song song chưa hợp nhất:** Bản Win64 chính (`VerticalSlice_KonohaNaruto.unity`) có 6 làng đẹp & 3C tốt nhưng người chơi xuất phát một mình (chưa nối hệ thống Đội hình 4 người, 7 chương cốt truyện, 49 nhân vật của `OpenWorld_Shinobi`); trong khi bản Three.js có Đêm Hội Đèn Lồng & 6 đồng đội trò chuyện nhưng chưa có chiến đấu AI và 5 làng còn lại.
3. **Nút thắt hiệu năng đa giác & độ lệch mỹ thuật NPC:** Bản Unity phát hành đang vẽ **`1.22M` tam giác (Thấp — `28.4 FPS`, 1% low `18.3 FPS`)** và **`2.08M` tam giác (Trung bình — `18.4 FPS`, 1% low `12.7 FPS`)** trên Intel UHD — gấp ~3–4 lần ngân sách tam giác tiêu chuẩn để chạy mượt 60 FPS. Đồng thời, NPC dân làng khối trụ phẳng và nội thất nhà trống trải tạo khoảng cách mỹ thuật lớn khi đứng cạnh Hero Naruto V7.

---

## 2. Bảng Chấm Điểm Chi Tiết 10 Trụ Cột (Benchmark: Genshin Impact = 10.0)

| # | Trụ cột đánh giá | Trọng số | Điểm | Mức tương đương | Bằng chứng kiểm tra thực tế |
| :-: | :--- | :-: | :-: | :--- | :--- |
| 1 | **Tạo hình nhân vật & Shader Anime** | 12% | **5.5 / 10** | Hero 6.8 · NPC 3.5 | `NarutoAnimeCel.shader` (556 dòng: Face SDF, ILM, Hair Angel Ring), `High_Portrait.png`, `06_Studio_NarutoV7_Face.png`, `After_Skill.png` |
| 2 | **Thế giới mở, Kiến trúc & Khám phá** | 14% | **5.8 / 10** | Ngoại thất 6.8 · Nội thất & POI 4.0 | `High_Konoha.png`, `Medium_Suna.png`, `Medium_Ame.png`, `interior_05_naruto_apartment.png` |
| 3 | **Điều khiển & Di chuyển (3C / Traversal)** | 12% | **7.0 / 10** | Cao (tiệm cận AA) | `NinjaPlayerController.cs` (1.204 dòng), `Docs/ActionQA/README.md`, `Docs/DuelQA/README.md` |
| 4 | **Chiến đấu, Nguyên tố & AI Địch** | 14% | **5.4 / 10** | Cơ học 1v1 7.0 · Chiều sâu đội hình/địch 4.0 | `CombatController.cs`, `EnemyAIController.cs`, `After_Duel.png`, `After_Skill.png` |
| 5 | **Cốt truyện, Nhiệm vụ & Hội thoại** | 12% | **3.0 / 10** | Điểm yếu lớn nhất | `DialogueRunner.cs` (`SubtitleUIEnabled = false`), `QuestAndStoryManager.cs` chưa gắn vào scene build chính |
| 6 | **Tiến trình nhân vật, Loot & Kinh tế RPG** | 8% | **3.8 / 10** | Mới ở mức cơ bản | Mới có Ryo + Mì Ramen Ichiraku trong bản chạy chính; chưa có cây Nhẫn Thuật, trang bị, mục tiêu hậu kỳ |
| 7 | **Âm thanh, Nhạc nền (OST) & Voice** | 8% | **4.5 / 10** | Đầy đủ nhưng còn mộc | `GameAudioManager.cs` (18 file WAV tổng hợp), thiếu nhạc cụ giao hưởng thật, ambience 3D & voice hô chiêu |
| 8 | **VFX, Ánh sáng & Bầu không khí** | 8% | **6.5 / 10** | Khá mạnh | `High_River.png` (bọt nước depth), `After_Skill.png` (Rasengan), `02_Explore_Night_LanternFestival.png` |
| 9 | **Giao diện (UI/UX) & Bản đồ** | 6% | **7.2 / 10** | Rất gọn, sạch, có gu | `ui_01_main_menu_1080p.png`, `ui_06_world_map_konoha_1080p.png`, `After_Avenue.png` |
| 10 | **Hiệu năng, Tối ưu & Kiến trúc** | 6% | **5.6 / 10** | QA 8.5 · FPS & Kiến trúc 4.3 | `Docs/AtmosphereQA/README.md` (1.22M–2.08M tris, 18–28 FPS), phân mảnh 3 nhánh scene/engine |
| | **TỔNG ĐIỂM CÓ TRỌNG SỐ** | **100%** | **5.4 / 10** | **Strong Vertical Slice** | |

---

## 3. Phân Tích Chuyên Sâu Từng Hạng Mục So Với Genshin Impact

### 3.1. Tạo Hình Nhân Vật & Shader Anime (`5.5 / 10`)
- **Genshin Impact làm gì để đạt 10/10:** Mọi nhân vật có topology khuôn mặt hoàn hảo kết hợp Face SDF shadow không gãy bóng, 40+ blendshape cảm xúc/lip-sync, quần áo nhiều lớp (vải bay, tua rua, kim loại phản chiếu theo góc nhìn) và NPC đồng nhất phong cách với nhân vật chính.
- **Game hiện tại đang ở đâu:**
  - `NarutoAnimeCel.shader` (Unity) và `AnimeCelEnhancer.js` (Three.js) đã triển khai đúng hướng (Face SDF, ILM 4 kênh, Kajiya-Kay hair sheen, warm skin SSS, rim light, smooth baked outline). Naruto V7 và 6 nhân vật biểu tượng (`Kakashi`, `Sakura`, `Sasuke`, `Hinata`, `Iruka`, `Jiraiya`) có dáng đứng, tỷ lệ và nhận diện trang phục tốt.
  - **Khoảng cách:** Trang phục Naruto nhìn cận (`High_Portrait.png`) còn phẳng ở phần ngực/tay (ít nếp gấp 3D, chưa có chi tiết đường may/cúc/dây đai nổi). Quan trọng hơn, **dân làng Konoha (`After_Skill.png`, `SliceStreet.png`) được ghép từ khối đơn giản tô vertex color phẳng**, tạo cảm giác hai game khác nhau ghép chung khung hình.

### 3.2. Thế Giới Mở, Kiến Trúc & Mật Độ Khám Phá (`5.8 / 10`)
- **Genshin Impact làm gì để đạt 10/10:** Nguyên tắc *"Quy luật 30 giây"* — đứng ở bất kỳ đâu trên Teyvat cũng thấy 2–3 điểm hút mắt (rương, Seelie, tháp phong ấn, địa hình đa tầng) nối tiếp nhau tự nhiên; địa hình điêu khắc hữu cơ; nội thất có ánh sáng ấm áp chi tiết.
- **Game hiện tại đang ở đâu:**
  - Có **6 đại nhẫn thôn** với tông màu, khí hậu và kiến trúc đặc trưng riêng (Konoha hoa anh đào, Suna vách đá đỏ & cọ, Ame mưa xám & tháp ống công nghiệp) là thành tựu rất đáng khen.
  - **Khoảng cách:**
    - Đường phố và khu đất còn quá thẳng và phẳng như mô hình đặt trên mặt bàn; tán cây anh đào/cây xanh ở gần lộ đa giác cạnh cứng (`High_Konoha.png`, `Medium_Ame.png`).
    - **Nội thất 245 căn nhà rất sơ sài** (`interior_05_naruto_apartment.png` chỉ có tường phẳng màu vàng, đồ nội thất khối hộp, thiếu ánh sáng nướng/AO góc phòng, lộ đường nối sàn màu đen).
    - **Thiếu mật độ tương tác khám phá:** Ngoài mở cửa, ăn mì Ichiraku và ngắm cảnh, thế giới chưa có rương kho báu ẩn, ấn chú giải đố Chakra, điểm quan sát mở bản đồ, hay nhiệm vụ ngẫu nhiên rải khắp 6 làng.

### 3.3. Điều Khiển & Di Chuyển — 3C (`7.0 / 10`)
- **Điểm mạnh vượt trội:** Có đủ bộ di chuyển đặc trưng Nhẫn Giả (Walk, Jog, Sprint, Nhảy kép, Dash i-frames, Leo tường, **Đi trên mặt nước bằng Chakra**, Bơi) kèm số liệu chống trượt chân `0.75 mm`, Foot IK, Look-At IK, Spring Bone tóc/dây băng trán.
- **Khoảng cách với Genshin:** Thiếu một cơ chế di chuyển tầm cao phóng khoáng như **Lượn cánh (Gliding)** (với Naruto có thể là *Bật cành/mái nhà liên hoàn — Roof-Running / Wire-Kunai Grapple* để lướt qua mái nhà Konoha hoặc lao từ đỉnh Vách Đá 7 Hokage xuống phố). Ngoài ra cần bổ sung hoạt ảnh phanh trượt (stop skid), xoay 180° mượt (pivot) và leo bám mép mái (ledge vault).

### 3.4. Chiến Đấu, Đội Hình & AI Địch (`5.4 / 10`)
- **Điểm mạnh:** Hệ thống Input Buffer `0.22s`, Dodge-Cancel, Micro-Hitstop `42–85ms`, Perfect Parry slow-mo, và 4 phản ứng nguyên tố Chakra trong `CombatController.cs` được viết rất đúng chuẩn Action RPG.
- **Khoảng cách với Genshin:**
  - Linh hồn chiến đấu của Genshin là **đổi nhanh 4 nhân vật (`1–4`) để kích hoạt phản ứng nguyên tố liên hoàn + Burst cắt cảnh điện ảnh**. Dù dự án đã viết sẵn `PartyManager.cs` & Đội 7, bản Win64 phát hành chính (`VerticalSlice_KonohaNaruto.unity`) đang để Naruto đi một mình, khiến cả hệ thống phản ứng nguyên tố & phối hợp Đội 7 chưa phát huy hết giá trị.
  - Quái/Boss còn quá ít chủng loại hành vi (chưa có cung thủ/ném shuriken tầm xa, nhẫn giả đánh bẫy, boss nhiều giai đoạn có cơ chế phá giáp/điểm yếu rõ ràng).

### 3.5. Cốt Truyện, Nhiệm Vụ, Tiến Trình & Âm Thanh (`3.0 – 4.5 / 10`)
- **Đây là khu vực chênh lệch lớn nhất:** Genshin giữ chân người chơi hàng trăm giờ bằng cốt truyện chạm cảm xúc, lồng tiếng sống động, nhạc giao hưởng đổi theo từng khu vực và vòng lặp nâng cấp nhân vật có chiều sâu.
- **Game hiện tại:** Bản Unity tắt phụ đề (`TODO_SUBTITLE`), chưa nối 7 chương cốt truyện (`QuestAndStoryManager.cs`) vào bản 6 làng phát hành, hoàn toàn thiếu giọng hô chiêu thức/biểu cảm âm thanh nhân vật, nhạc nền synth còn đơn giản, và vòng lặp tiến trình mới dừng ở Ryo + Mì Ramen.

### 3.6. Hiệu Năng & Kiến Trúc (`5.6 / 10`)
- **Cảnh báo đỏ từ số liệu thực đo (`Docs/AtmosphereQA/README.md`):**
  - Bản Unity Win64 trên Intel UHD (1080p) đang dựng **1.220.570 tam giác/khung (Thấp: 28.42 FPS, 1% low 18.32 FPS)** và **2.087.811 tam giác/khung (Trung bình: 18.38 FPS, 1% low 12.70 FPS)**.
  - Trên máy có GPU rời (RTX 3060/4060) game sẽ chạy mượt hơn nhiều, nhưng với chuẩn tối ưu kiểu Genshin Impact (vốn chạy 60 FPS trên cả máy tầm trung/điện thoại), mức >1.2 triệu tam giác cho một khu phố là **quá thừa hình học tĩnh không được gộp LOD/Occlusion Culling**.
- **Rủi ro phân mảnh:** Hiện cùng lúc tồn tại 3 bản: `VerticalSlice_KonohaNaruto.unity`, `OpenWorld_Shinobi.unity`, và `Tools/ThreeLookDev/` (Three.js). Cần chọn **một nhánh chủ lực duy nhất** (khuyến nghị: Unity URP Win64 làm bản game hoàn chỉnh, Three.js giữ vai trò Web Demo / LookDev Showcase nhẹ) để dồn 100% nội dung vào cùng một trải nghiệm.

---

## 4. Lộ Trình 4 Giai Đoạn Để Đưa Game Lên Chuẩn `7.5 – 8.5 / 10` (Tiệm Cận Trải Nghiệm Genshin)

### Giai đoạn 1 — Hợp Nhất Kiến Trúc & Đạt Chuẩn 60 FPS (Ưu tiên #1)
1. **Hợp nhất hệ thống vào một bản chơi chính duy nhất:** Đưa **Đội 7 đổi nhân vật tức thì (`1–4`: Naruto Phong, Sasuke Lôi/Hỏa, Sakura Y Thuật/Thổ, Kakashi Lôi/Thủy)** + **Chuỗi nhiệm vụ 6 Làng** trực tiếp vào scene chính `VerticalSlice_KonohaNaruto` (không để nằm rời ở `OpenWorld_Shinobi`).
2. **Cắt giảm 60–70% tam giác mỗi khung hình (`2.08M → <550K`):**
   - Áp dụng **Occlusion Culling** + **HLOD** cho dãy nhà 6 làng (nhà xa >90m đổi sang khối proxy 1 draw call).
   - Bật **GPU Instancing** cho cây cối, hoa cỏ, đèn lồng, cột cờ; tắt đổ bóng động cho chi tiết nhỏ >35m.
   - Đẩy FPS trên Intel UHD lên ổn định `45–60 FPS` (Low/Med) và khóa cứng `60+ FPS` trên GPU tầm trung.

### Giai đoạn 2 — Thổi Hồn Vào Vòng Lặp Khám Phá & Cốt Truyện (Tăng mạnh nhất trải nghiệm)
1. **Kích hoạt hệ thống Hội Thoại & Nhiệm Vụ có chiều sâu:** Bật khung hội thoại tiếng Việt rõ đẹp, xây dựng ít nhất **1 tuyến nhiệm vụ chính xuyên 6 làng (6–8 giờ chơi)** + **nhiệm vụ phụ tại Văn phòng Hokage (Cấp D → S)**.
2. **Áp dụng "Quy luật 30 giây" của Genshin vào 6 làng:**
   - Rải **60–100 Rương Nhẫn Cụ / Cuộn Thư Cổ**, **Ấn Chú Chakra giải đố** (dùng đúng hệ Phong/Hỏa/Lôi/Thủy của Đội 7 để mở khóa), **Đài Quan Sát mở bản đồ** và **Thử thách chạy mái nhà tính giờ**.
   - Bổ sung cơ chế **Dây Kunai / Bật Mái Nhà (Shinobi Grapple & Roof-Dash)** thay thế vai trò Glider của Genshin.
3. **Vòng lặp RPG thực thụ:** Thêm **Cây Nhẫn Thuật (Skill Tree)** mở khóa biến thể chiêu, **Trang bị Nhẫn Cụ & Bùa Chú** (tương tự Vũ khí & Thánh Di Vật nhẹ), và hệ thống **Nấu ăn / Công thức Mì Ichiraku** buff chỉ số khám phá/chiến đấu.

### Giai đoạn 3 — Nâng Cấp Mỹ Thuật Đồng Bộ (Xóa khoảng cách Hero vs NPC & Nội thất)
1. **Đồng bộ chuẩn mỹ thuật NPC:** Thay toàn bộ dân làng dạng khối trụ phẳng bằng bộ khung Humanoid tối ưu có cùng anime cel-shading và tỷ lệ với Naruto/Đội 7 (tái sử dụng 4–5 base mesh + biến thể tóc/kimono/màu vải).
2. **Nâng cấp tán cây & 5 nội thất biểu tượng:** Chuyển tán cây sang kỹ thuật **alpha-card foliage + normal chuyển hướng hình cầu (spherical vertex normals)** giống hệt cây trong Genshin Impact (mềm, mượt, không góc cạnh). Tập trung làm thật sâu **6–8 nội thất cốt lõi** (Quán Ichiraku, Văn phòng Hokage, Căn hộ Naruto, Học Viện, Cửa hàng Vũ khí, Dinh các Kage) có Baked Lightmap/AO ấm áp thay vì dàn trải 245 phòng hộp trống.
3. **Thêm Chu kỳ Ngày–Đêm 24h động** gắn với sinh hoạt NPC (sáng mở chợ, tối thắp đèn lồng rực rỡ).

### Giai đoạn 4 — Chiến Đấu Điện Ảnh & Âm Thanh Có Hồn
1. **Burst Camera & Đổi Nhân Vật Nguyên Tố:** Khi tung chiêu cuối (`Q` / Ultimate) có 0.8–1.2s cắt cảnh góc máy động (đúng chất Genshin Burst), kích hoạt phản ứng nguyên tố có số sát thương màu sắc đặc trưng, decal cháy/nứt đất và impact frame.
2. **Đa dạng hóa hệ sinh thái Địch & Boss 6 Làng:** Mỗi làng có ít nhất 2–3 kiểu địch đặc trưng (cận chiến, tầm xa, thuật sĩ) + 1 Boss chính có thanh phá giáp (Poise) và 2 pha rõ rệt.
3. **Nâng cấp Âm thanh:** Dùng nhạc cụ dân tộc Nhật Bản chất lượng cao (Shamisen, Shakuhachi, Taiko, đàn dây) cho từng làng, âm thanh môi trường 3D (tiếng nước chảy, lửa bếp mì, mưa gõ mái tôn) và bổ sung tiếng hô ngắn/tiếng gắng sức lúc tung chiêu & né đòn.

---

## 5. Kết Quả Đợt Nâng Cấp Đồ Họa Chuẩn Genshin Impact (Đã Thực Thi & Kiểm Chứng 2026-12-29)

Theo định hướng ưu tiên nâng cấp đồ họa trước (tạm giữ nguyên cốt truyện & nhiệm vụ), toàn bộ 6 hạng mục hình ảnh cốt lõi trên cả **Blender 5.2**, **Unity URP Win64** và **Three.js 0.188** đã được triển khai, biên dịch lại và kiểm chứng tự động:

### 5.1. Các Nâng Cấp Hình Ảnh Chính Đã Hoàn Thiện
1. **Tán cây & thực vật phong cách Genshin Impact / Studio Ghibli (`GardenMesh.cs`, `GardenWind.shader`, `VillageGardens.cs`):**
   - Thay thế hình khối cầu đa giác góc cạnh + chiếu sáng per-vertex cũ bằng tán mây hữu cơ trơn liên tục (`10×5` mượt) với pháp tuyến cầu hướng lên (*upward-biased spherical normals*) và chiếu sáng **per-pixel** có **xuyên sáng ngược nắng (backlit leaf SSS)**, viền sáng vàng đỉnh tán và vệt màu nước tán lá mềm trên toàn bộ 6 làng (hoa anh đào Konoha, zelkova, phong đỏ Làng Đá, muồng vàng Làng Mây, nguyệt quế Làng Sương Mù/Mưa).
2. **Đồng bộ mỹ thuật Dân Làng Konoha với Hero Naruto V7 (`build_village_life.py`, `NarutoWorldCel.shader`, `VillageLifeCel.mat`):**
   - Nâng cấp mắt anime 2 ánh sáng (double catchlight + mống mắt có sắc độ), má hồng đào ấm và đổ bóng nếp vải kimono trong Blender (`VillageLife.fbx` + `Konoha_NPCs_HD.glb`).
   - Thêm pass **viền mực anime `Contour`** (tự mờ theo khoảng cách), dải SSS ấm sát ranh giới bóng, viền sáng rim light, bóng mây trôi (`VillageAtmosphere.hlsl`) và `DepthOnly` cho toàn bộ dân làng.
3. **Mặt nước kênh phong cách Fontaine / Liyue (`NarutoWaterStylized.shader`, `KonohaEnvironmentShaders.js`):**
   - Bổ sung lưới ánh sáng đáy nước động (*animated underwater caustics*) vùng nước nông và quanh trụ cầu đỏ, ánh nắng kim cương lấp lánh trên sóng nước và lớp bọt bờ mềm hơn trên cả Unity lẫn Three.js.
4. **Ánh sáng khí quyển, Hero, Kiến trúc & Nội thất (`VillageAtmosphere.hlsl`, `NarutoAnimeCel.shader`, `NarutoAnimeTriplanarCel.shader`, `VillagePalette.shader`, `KonohaDoorManager.cs`, `KonohaAnimePostProfile.asset`):**
   - Tán xạ ánh nắng vàng (Mie scattering) bọc quanh vách đá 7 tượng Hokage và mái nhà xa; tăng cường SSS ấm khuôn mặt & vòng sáng tóc Hair Angel Ring cho Naruto V7; thêm AO chân tường/góc trần + đèn vàng ấm trong nội thất (khử cảm giác hộp vàng phẳng) và cân chỉnh ACES Filmic + độ bão hòa/tương phản rực rỡ chuẩn anime.

### 5.2. Kết Quả Kiểm Chứng Tự Động & Hiệu Năng Thực Đo (Intel UHD, 1920×1080)
- **Unity Win64 (`Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe`):** **141/141 bài kiểm tra PASS** (`Interface 21/21`, `Movement 39/39`, `Collision 7/7`, `Door/Interior 9/9`, `6 Villages 56/56`, `Skills 9/9`, `0 shader errors`).
- **Three.js 0.188 (`Tools/ThreeLookDev/`):** **0 console errors, 0 warnings, 100% HTTP 200 OK**, `302` draw calls trên cảnh kênh nước caustic.

| Mức đồ họa (1920×1080 Intel UHD) | Trước nâng cấp (`Release.json`) | Sau nâng cấp đồ họa Genshin | Thay đổi |
| :--- | :---: | :---: | :---: |
| **Thấp (Low) — Avg FPS / 1% Low** | `28.42` / `18.32 FPS` (`27.50 ms GPU`) | **`30.68`** / **`20.12 FPS`** (`25.58 ms GPU`) | **`+8.0% FPS`**, **`+9.8% 1% Low`** |
| **Trung bình (Med) — Avg FPS / 1% Low** | `18.38` / `12.70 FPS` (`44.52 ms GPU`) | **`20.32`** / **`14.55 FPS`** (`40.24 ms GPU`) | **`+10.6% FPS`**, **`+14.6% 1% Low`** |

### 5.3. Bằng Chứng Ảnh Sau Nâng Cấp (`Docs/Upgrade_Evidence/Unity_Genshin_Upgrade/`)
- `High_Konoha.png`, `High_Portrait.png`, `High_River.png`, `Naruto_E_20.png`, `ui_08_arrival_banner_suna_1080p.png`, `ui_09_gameplay_hud_clean_1080p.png`, `Medium_Suna.png`, `Medium_Kiri.png`, `Medium_Kumo.png`, `Medium_Iwa.png`, `Medium_Ame.png`, cùng `08_ThreeJS_Genshin_Water_Caustics.png`.

