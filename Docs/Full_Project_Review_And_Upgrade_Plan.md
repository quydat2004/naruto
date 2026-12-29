# Đánh Giá Toàn Diện Dự Án Naruto & Kế Hoạch Nâng Cấp Đồ Họa + Chuyển Động (Blender 5.2 + Three.js + Unity URP)

**Ngày đánh giá:** 2026-12-29  
**Phạm vi:** Toàn bộ kiến trúc game khám phá thế giới Naruto (Unity URP 2022.3.62f3, Blender 5.2.3 LTS Authoring Pipeline, Three.js 0.188 WebGL2 Engine).

---

## 1. Hiện Trạng & Các Điểm Yếu Cốt Lõi Phát Hiện Khi Review

Qua kiểm tra trực tiếp mã nguồn, shader, script Blender và toàn bộ ảnh/video chụp thực tế (`_Backups/NarutoV2_Review/`, `Docs/VisualQA/`, `Docs/VillageLife/`, `Docs/HD_Upgrade_Evidence/`), dự án đã có khung gameplay 6 làng vững chắc nhưng tồn tại **6 nhóm hạn chế lớn làm giảm độ sống động & tính chân thực**:

### 1.1. Mô Hình & Texture Hero Naruto (`build_naruto_v2_hero.py`, `generate_naruto_v2_textures.py`)
1. **Đường gãy hình học ở 2 thái dương (Temple Crease Artifact):** Trong `build_sculpted_head()`, phép nối rẽ nhánh `ct >= 0` và `ct < 0` tại góc ±90° tạo ra đường gãy normal thẳng đứng ngay dưới băng trán, hiện thành 2 mảng xám tối dọc hai bên mặt khi chiếu sáng 3/4.
2. **Tóc kiểu "vương miện dứa" thiếu tự nhiên:** Lớp mũ tóc (`bm_cap`) hình trứng màu vàng lộ rõ giữa các gai tóc đặt đều nhau như hình sao; thiếu lớp tóc mái bất đối xứng mềm mại ôm thái dương và gò má kiểu Naruto Shippuden thật.
3. **Khuôn mặt thiếu khối môi/mũi và độ ấm dưới da (SSS):** Mũi nhỏ và hơi tối phẳng, miệng chỉ là 1 nét kẻ 2D mảnh thiếu độ đầy môi dưới; tông da hơi xám lạnh thiếu sắc hồng ấm tự nhiên.
4. **Áo khoác & quần dạng ống trơn, bị bóp eo khi vận động mạnh:**
   - Thiếu **sọc cam đặc trưng trên vai/tay áo Shippuden**, thiếu **huy hiệu xoáy đỏ Uzumaki trên tay trái**, thiếu đường gân nếp gấp khuỷu tay/đầu gối và túi đùi.
   - Phần gấu áo dưới bị chia trọng số (`Spine` + `Hips`) không đều nên khi cúi sâu tung Rasengan (`06_extreme_rasengan_lunge.png`), gấu áo co rút thành dải đen mảnh kẹp vào hông.
5. **Tư thế Idle & Chuyển động còn cứng:** Đứng Idle tay thả khá thẳng sát người, thiếu nhịp thở rõ rệt ở lồng ngực/xương đòn và chuyển trọng tâm contrapposto sống động; khi Sprint hai cánh tay kéo thẳng sau khá cứng; khi tung Rasengan cánh tay vươn quá thẳng mỏng thiếu lực vai và độ khum bàn tay ôm cầu chakra.

### 1.2. Dân Làng & NPC Konoha (`build_village_life.py`, `VillageResident.cs`)
1. **Hình khối thô kiểu block phẳng (`SliceStreet.png`, `SliceChef.png`):** NPC được ghép từ các khối `loft`/`box`/`oval` rời rạc, màu đỉnh phẳng (flat vertex color), không có nếp vải, không có AO hốc sâu hay đổ bóng mềm tự nhiên.
2. **Lỗi động tác của Đầu bếp Teuchi:** Trong `VillageResident.cs`, quỹ đạo muôi múc nước dùng đi qua chính giữa trước mặt khiến cánh tay phải che ngang mũi/mắt của đầu bếp (`SliceChef.png`).

### 1.3. Đồ Họa Thế Giới Konoha (`upgrade_konoha_pbr_maps.py`, `NarutoAnimeTriplanarCel.shader`)
1. **Cỏ quá xanh neon & lặp gạch:** `VS_MeadowGrass_Albedo.png` có độ bão hòa xanh quá chói so với đá lát vàng nắng và nhà gỗ truyền thống Konoha.
2. **Thiếu chiều sâu tiếp xúc & không khí:** Môi trường cần độ tương phản bóng râm ấm-lạnh hài hòa hơn, viền sáng hoàng hôn/chiều vàng trên mái ngói, gợn nước phản chiếu bầu trời, cỏ/hoa đung đưa theo gió và cánh hoa anh đào/hơi nước bốc lên sống động.

### 1.4. Hệ Thống Three.js (`Tools/ThreeLookDev/`)
1. **Chưa phải game khám phá chơi được:** Hiện `Tools/ThreeLookDev/` chỉ là trình xem tĩnh (OrbitControls xoay từng file `.glb` rời: Naruto đứng trên bục, Ichiraku riêng, Phố riêng, Tượng Hokage riêng).
2. **Tài sản GLB bị cũ (25/12/2026)** và chưa kết hợp thế giới Konoha liền mạch, chưa có nhân vật điều khiển, chưa có NPC sống, chưa có vật lý di chuyển/va chạm mặt đường-cầu, chưa có hiệu ứng Rasengan/Ảnh Phân Thân/Hơi mì/Hoa anh đào trong Three.js.

---

## 2. Kiến Trúc Nâng Cấp Thống Nhất (Blender 5.2 → Three.js + Unity URP)

1. **Blender 5.2 — Hero Naruto V6 "Lifelike Shippuden":**
   - Khắc phục triệt để đường gãy thái dương bằng bề mặt đầu liên tục C2, tạc sống mũi/môi mềm có chiều sâu, mắt xanh sapphire nhiều tầng ánh sáng.
   - Tóc Shippuden bất đối xứng nhiều tầng (tóc mái ôm thái dương che hở trán, chỏm đỉnh phân lớp có độ cong tự nhiên, gáy kín tự nhiên — loại bỏ cảm giác mũ trứng/quả dứa).
   - Trang phục may đo chân thực: bổ sung sọc cam vai-tay áo, huy hiệu Uzumaki tay trái & lưng, nếp gấp vải 3D ở khuỷu tay/cổ tay/gấu áo/đầu gối/ống quần phồng, sửa hoàn toàn trọng số gấu áo chống co bóp hông.
   - Thư viện chuyển động V6 (`shinobi_locomotion_lib.py` + `bake_action_pass.py`): nâng cấp Idle (nhịp thở lồng ngực, chuyển trọng tâm, xoay đầu quan sát tự nhiên), Walk/Jog/Shinobi Sprint (đánh tay tự nhiên có độ trễ cổ tay, khuỷu cong mềm khí động học, bước chân tiếp đất rõ gót-mũi), Rasengan (giữ lực vai + bàn tay khum ôm cầu), Interact/Wave (vẫy tay chào NPC khi khám phá), đồng bộ toàn bộ sang cả `Naruto_Hero_V2.fbx`, `ActionPass.fbx` và `Naruto_Hero_V2_HD.glb`.
2. **Blender 5.2 — Dân Làng Konoha Sống Động + Thế Giới Khám Phá Hợp Nhất:**
   - Nâng cấp `build_village_life.py`: làm mịn Subdivision, tạp dề/kimono rủ tự nhiên, nướng Ambient Occlusion + sắc độ da ấm vào vertex color cho Unity (`VillageLife.fbx`) và xuất thêm bộ NPC Konoha hoàn chỉnh có khớp xương/chuyển động (`Konoha_NPCs_HD.glb`) cho Three.js.
   - Nâng cấp bộ texture PBR Konoha (`upgrade_konoha_pbr_maps.py`): điều chỉnh cỏ sang xanh đồng cỏ tự nhiên pha ánh nắng ấm, tăng độ sâu mạch đá lát, vân gỗ tuyết tùng và phù điêu đá 7 tượng Hokage.
   - Xuất thế giới Konoha khám phá liền mạch `Konoha_World_Playable.glb` + dữ liệu cao độ/điều hướng `konoha_world_nav.json` (Cổng Nam → Đại Lộ Đèn Lồng → Chợ Trái Cây → Cầu Đỏ Kênh Nước → Quán Mì Ichiraku → Quảng Trường & 7 Tượng Hokage).
3. **Three.js 0.188 — Engine Khám Phá Thế Giới Naruto + LookDev Studio Thế Hệ Mới:**
   - **Chế độ Khám Phá (Playable World Exploration):** Người chơi đóng vai Naruto di chuyển tự do (`WASD`, `Alt` đi bộ, `Shift` chạy Ninja, `Space` nhảy/nhảy kép, `C` lướt né, `E` Rasengan có ánh sáng động & xoáy gió, `Q` Ảnh Phân Thân, `F` tương tác Teuchi ăn mì Ichiraku / trò chuyện dân làng / ngắm tượng Hokage, `M` bản đồ & dịch chuyển nhanh, `1–4` đổi thời gian trong ngày).
   - **Đồ họa & Chuyển động sống động chuẩn `web-game-dev`:** Fixed timestep 60Hz, vòng lặp zero-GC, shader lai PBR + Subsurface Scattering da ấm + Kajiya-Kay hair specular halo + nước kênh phản chiếu gợn sóng + cỏ & hoa anh đào `InstancedMesh` đung đưa theo gió + bóng tiếp xúc dưới chân + Head Look-At IK hướng về NPC/cảnh vật + Spring Physics cho dây băng trán/tóc/gấu áo + nháy mắt & biểu cảm khuôn mặt tự động.
   - **Chế độ Studio LookDev (`Tab`):** Giữ và nâng cấp bộ soi cận cảnh Naruto V6, Dân Làng Konoha, Quán Mì Ichiraku, Phố Chính và 7 Tượng Hokage (chế độ `Hybrid Realism`, `Anime Cel`, `PBR Studio`, `Normal`, `Wireframe`).
4. **Đồng Bộ Unity URP & Build Windows64:**
   - Cập nhật script `Assets/Game/NPC/VillageResident.cs` (sửa cánh tay & muôi đầu bếp Teuchi không che mặt).
   - Đồng bộ đầy đủ asset Blender 5.2 mới (`Naruto_Hero_V2.fbx`, `ActionPass.fbx`, bộ texture 2K `NarutoV2_*.png`, `VillageLife.fbx`) sẵn sàng reimport vào Unity URP.

---

## 3. Kết Quả Thực Thi & Kiểm Chứng Thực Tế (2026-12-29)

### 3.1. Nâng Cấp Nhân Vật & Hoạt Ảnh Trong Blender 5.2.3 LTS
- **Hero Naruto V7 (`Tools/HeroAuthoring/build_naruto_v2_hero.py`, `generate_naruto_v2_textures.py`, `shinobi_locomotion_lib.py`):**
  - Tóc vàng nắng Shippuden phân tầng rõ nét, chừa thoáng bản thép băng trán Konoha khắc xoáy Làng Lá và viền vải xanh navy trên/dưới.
  - Sửa đổ bóng mũi sắc nét, lông mày vàng tự nhiên, cổ áo đứng cam Shippuden lót trong tối màu, khóa kéo ngực kim loại mờ ôm sát bề mặt (xóa hoàn toàn lỗi thanh ống nổi), sọc cam vai-tay liên tục và nới gấu áo hông chống xuyên đùi khi chạy/Rasengan.
  - Bổ sung 22 clip hoạt ảnh 60 FPS đầy đủ (`Idle`, `Walk`, `Jog`, `Run`, `Jump`, `Fall`, `Land`, `Dash`, `Dodge`, `Combo1–3`, `Rasengan`, `ShadowClone`, `KunaiThrow`, `Guard`, `Wave`, `Cheer`, `Climb`, `Swim`, `Hit`, `Knockdown`) — xuất đồng bộ sang `Naruto_Hero_V2.fbx` (16.62 MB), `ActionPass.fbx` (4.84 MB) và `Naruto_Hero_V2_HD.glb` (7.11 MB).
- **Bộ 6 Nhân Vật Biểu Tượng Konoha (`Tools/HeroAuthoring/export_team7_threejs.py`):**
  - Xuất mới toàn bộ 6 nhân vật chi tiết cao từ `Assets/Characters/*/Authoring~/*.blend` với vật liệu `Principled BSDF` chuẩn Three.js, mở ẩn armature và gắn slot NLA Blender 5.2 đầy đủ **5 clip animation (189–207 kênh/clip)** cho từng nhân vật:
    - `Kakashi_HD.glb` (3.53 MB), `Sakura_HD.glb` (3.17 MB), `Sasuke_HD.glb` (3.35 MB), `Hinata_HD.glb` (2.96 MB), `Iruka_HD.glb` (2.12 MB), `Jiraiya_HD.glb` (2.28 MB).
- **Thế Giới Khám Phá Konoha (`Tools/WorldAuthoring/export_threejs_lookdev_glbs.py`):**
  - Giữ nguyên 100% chi tiết `Konoha_HeroLandmarks` (Quán Mì Ichiraku, Cổng Nam, đạo cụ phố) và `Konoha_TerrainRoads`, nén thông minh các lưới kiến trúc/vách núi thừa (riêng `Cliff • carved gallery` giảm từ 697K xuống 214K polys), loại bỏ phát sáng sai trên tán lá/rèm noren và cân bằng độ sáng cửa sổ shoji.

### 3.2. Nâng Cấp Đồ Họa, Shader & Cơ Chế Khám Phá Trong Three.js 0.188
- **Ánh Sáng & Shader Lai Chân Thực (`LightingPresets.js`, `AnimeCelEnhancer.js`):**
  - Cân chỉnh HDR & `scene.environmentIntensity` theo từng khung giờ (`Bình Minh [1]`, `Chiều Vàng [2]`, `Hoàng Hôn [3]`, `Đêm Hội Đèn Lồng [4]`, `Studio`) — khắc phục triệt để lỗi lóa trắng ban ngày và sương mù trắng ban đêm.
  - Shader lai PBR + Subsurface Scattering ấm trên da + Kajiya-Kay hair sheen + viền sáng silhouette có giới hạn độ chói + bóng tiếp xúc dưới chân + đèn lồng & cửa sổ shoji phát sáng ấm về đêm.
  - Khắc phục lỗi đốm sao trắng trên bầu trời ban ngày bằng bộ lọc theo độ sáng bầu trời (`skyLum`).
- **Môi Trường & VFX Sống Động (`KonohaEnvironmentShaders.js`):**
  - Kênh nước Konoha GLSL 2 mặt (`DoubleSide`) phản chiếu bầu trời + **vòng sóng Chakra xanh ngọc khi Naruto đi trên mặt nước**.
  - Tán hoa anh đào & cây xanh alpha-cutout đung đưa theo gió, cỏ tương tác rẽ theo bước chân Naruto, cánh hoa anh đào hình trái tim rơi, hơi mì ramen mềm tại Ichiraku, đom đóm phát sáng ban đêm, chim bay lượn trên bầu trời Konoha, Rasengan đa lớp ánh sáng động và phi tiêu Kunai 3D.
- **Gameplay Khám Phá & Hệ Thống Nhân Vật (`NarutoCharacterController.js`, `KonohaResidentsSystem.js`, `KonohaAudioEngine.js`):**
  - Điều khiển Naruto tự do (`WASD`, `Shift` Chạy Ninja, `Space` Nhảy kép, `C` Lướt né, `E` Rasengan, `Q` Ảnh Phân Thân chạy đội hình song hành, `R` Ném Kunai, `J` Võ thuật 3 đòn, `F` Giao tiếp/Ăn Mì Ichiraku, `H` Ăn mì hồi phục, `M` Bản đồ dịch chuyển nhanh, `Tab` Studio LookDev).
  - **Chakra Đi Trên Mặt Nước** ngay trên dòng kênh Konoha kèm âm thanh bước chân nước.
  - 6 đồng đội Làng Lá (`Iruka`, `Hinata`, `Kakashi`, `Jiraiya`, `Sakura`, `Sasuke`) đứng đúng vị trí mang tính biểu tượng, tự động xoay đầu nhìn Naruto (Head Look-At IK), chớp mắt, thực hiện động tác riêng khi giao tiếp (Sakura hồi đầy 100% HP & Chakra), kèm hệ thống tối ưu distance-culling theo khoảng cách và bảng tiến trình **Hành Trình Konoha**.

### 3.3. Kiểm Chứng QA Trực Quan (Playwright MCP)
- **Console:** `0 errors, 0 warnings` (đã chuyển sang `THREE.PCFShadowMap`, sửa lỗi null-tool trên tab `Living NPCs` Studio).
- **Network:** `100% HTTP 200 OK` (0 lỗi tải tài sản GLB/JSON/texture).
- **Ảnh chụp kiểm chứng (`Docs/Upgrade_Evidence/`):**
  - `01_Explore_Bridge_Kakashi_Jiraiya.png` — Cầu Đỏ, Naruto V7, Kakashi, Jiraiya, Sakura & Sasuke phía xa.
  - `02_Explore_Night_LanternFestival.png` — Đêm Hội Đèn Lồng xanh thẫm ánh trăng & đèn lồng/shoji ấm áp.
  - `03_Explore_WaterWalk_Rasengan.png` — Vận Chakra đi trên mặt kênh Konoha với vòng sóng xanh ngọc.
  - `04_Explore_Sunset_HokagePlaza_Team7.png` — Hoàng Hôn Đỏ tại Quảng trường Dinh Hokage cùng Đội 7.
  - `05_Explore_Ichiraku_Ramen.png` — Quán Mì Ichiraku với Chú Teuchi (sửa tay muôi), Chị Ayame, 2 thực khách & hơi mì.
  - `06_Studio_NarutoV7_Face.png` — Cận cảnh Studio Naruto V7 (băng trán, mắt, tóc, cổ áo, khóa kéo).
  - `07_Studio_Sasuke_Showcase.png` — Trình diễn Studio Uchiha Sasuke với đầy đủ animation.
