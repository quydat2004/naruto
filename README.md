# Naruto Open World — Game Thế Giới Mở Anime (Unity URP • Windows64)

> **Fan game cá nhân** phong cách anime stylized (Unity **2022.3.62f3** + URP **14.0.12** + Blender **5.2.3 LTS**). Toàn bộ nhân vật Đội 7, shader cel/nước/fog, chunk thế giới mở, biểu tượng game và nhạc nền/SFX đều được tự dựng hoặc tự tổng hợp, **không sao chép tài sản thương mại**.

---

## 1. Cách Mở & Chơi Ngay Bản Build Windows64 Độc Lập
1. Chạy trực tiếp tệp: **`Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe`** *(hoặc mở project bằng Unity `2022.3.62f3`, chạy menu `Tools → Naruto → Gate 7 - Run Full QA Audit & Build Final Windows64 Release` để tự build lại)*.
2. Game khởi động tại **Menu Chính (`MainMenu`)**:
   - **Chơi Mới (New Game):** Bắt đầu tại cổng Nam Làng Lá Konoha với Đội 7 (Naruto, Sasuke, Sakura, Kakashi), bản đồ phủ sương Fog of War tối hoàn toàn ngoại trừ vùng nhỏ quanh Konoha.
   - **Tiếp Tục / Tải Game (3 Ô Lưu):** Khôi phục chính xác vị trí, đội hình, nhiệm vụ, Ryo, kỹ năng, trang bị và toàn bộ sương bản đồ đã mở.
   - **Cài Đặt:** Chọn sẵn mức đồ họa **Thấp** (tối ưu cho Intel UHD 1080p ~36–50 FPS), **Trung bình (MSAA 2x)** hoặc **Cao (MSAA 4x)**, độ khó **Dễ / Thường / Khó**, âm lượng, VSync, FPS cap và **Giảm rung/chớp cho người nhạy cảm**.

---

## 2. Hướng Dẫn Điều Khiển (Bàn Phím, Chuột & Tay Cầm)
| Hành động | Bàn phím & Chuột | Tay cầm (Gamepad) |
|---|---|---|
| Di chuyển | `W / A / S / D` hoặc Mũi tên | Cần trái (Left Stick) |
| Chạy nhanh & **Leo tường/vách đá bằng Chakra** | Giữ `Left Shift` | Nút bấm cần trái (`L3`) |
| Nhảy / Nhảy kép | `Space` | Nút `A` / `Cross` |
| **Chạy trên mặt nước / Bơi** | Chạy xuống nước khi còn Chakra (hết Chakra tự chuyển sang Bơi) | Tự động theo Chakra |
| Xoay & Thu phóng Camera | Giữ `Chuột Phải` + kéo • Cuộn chuột | Cần phải |
| Combo 3 đòn thường / Đòn nặng / Ném Kunai | `Chuột Trái` (hoặc `J`) / `K` / `R` | `X` / `Y` / `RB` |
| Kỹ năng đặc trưng (Rasengan / Chidori / Anh Hoa / Raikiri) | `E` | `LB` |
| Chiêu cuối (Ảnh Phân Thân / Thiên Điểu Lưu / Chưởng Tiên / Kamui) | `X` hoặc `V` | `RT` |
| Đỡ & Phản đòn đúng nhịp (Parry) / Né Dash bất tử | `F` (hoặc `Left Ctrl`) / `C` | `LT` / `B` |
| Khóa mục tiêu nhẹ | `Q` hoặc `Chuột Giữa` | `R3` |
| **Đổi thành viên Đội 7 (4 người)** | Phím `1 / 2 / 3 / 4` hoặc `Tab` | D-Pad |
| **Bản đồ Thế Giới Fog of War & Fast Travel** | `M` (Zoom bằng cuộn chuột, kéo chuột di chuyển, nhấn `★` để dịch chuyển) | `Back / Select` |
| Tương tác NPC (Nhiệm vụ / Cửa hàng / Sư phụ) | `G` | `Y` khi gần NPC |
| Menu Tạm Dừng & 9 Tab Hệ Thống | `Esc` • Phím nhanh: `I` (Túi), `J` (Nhiệm vụ), `K` (Kỹ năng), `P` (Đội hình), `B` (Cửa hàng) | `Start` |

---

## 3. Cấu Trúc Project Unity & Source Blender
```text
Naruto/
├── Assets/
│   ├── Editor/                         # Bộ công cụ import, build & QA tự động (Gate 0 → Gate 7)
│   ├── Game/
│   │   ├── Animation/                  # ShinobiAnimationRigController (IK/BlendTree), SecondaryMotion & CastOrganicMotionBridge (49 NV)
│   │   ├── Audio/                      # GameAudioManager.cs (nhạc ngũ cung crossfade & SFX chiến đấu/jutsu tự tổng hợp)
│   │   ├── Benchmark/                  # Bộ kiểm chứng & đo hiệu năng tự động Win64 (Gate 0 → Gate 7)
│   │   ├── Characters/                 # NarutoHero (166), SasukeHero (168), SakuraHero (161), KakashiHero (181)
│   │   │   ├── <Hero>Hero/Authoring~/  # File gốc Blender .blend của Đội 7
│   │   │   └── Cast/                   # CharacterRosterDatabase.cs (đủ 49 nhân vật)
│   │   ├── Combat/                     # CombatController.cs & ElementalReactionSystem (4 phản ứng nguyên tố)
│   │   ├── Core/                       # GraphicsQualityConfig & GraphicsQualityManager (Thấp/TB/Cao)
│   │   ├── Dialogue/                   # DialogueRunner.cs (cấu trúc lineId/speaker, tắt sub TODO_SUBTITLE)
│   │   ├── Enemies/                    # EnemyAIController.cs (AI tuần tra, đuổi, Boss 2 giai đoạn)
│   │   ├── Map/                        # FogOfWarSystem.cs (2048×2048 R8) & WorldMapAndMinimapUI.cs
│   │   ├── NPC/                        # VillageNPCController.cs (sinh hoạt ngày/đêm, trú mưa, né giao tranh)
│   │   ├── Party/                      # PartyManager.cs & PartyMemberAI.cs (đội hình 4 người + Sakura tự hồi máu)
│   │   ├── Player/                     # NinjaPlayerController.cs (3C leo tường/đi nước) & NinjaThirdPersonCamera.cs
│   │   ├── Progression/                # PlayerProgressionAndEconomy.cs (Ryo, Cửa hàng, Rèn, Cấp độ, Kỹ năng, Thành tựu)
│   │   ├── Quests/                     # QuestAndStoryManager.cs (7 chương chính + Hậu Game + 5 hoạt động phụ)
│   │   ├── Rendering/                  # Presets URP (Low/Med/High) & Shaders (AnimeCel, WorldCel, Water, FogMapUI, ChakraVFX)
│   │   ├── Resources/                  # CharacterRosterDatabase.asset, GraphicsQualityConfig.asset, WorldMap_Base.png, GameIcon
│   │   ├── Save/                       # GameSaveSystem.cs (3 ô JSON + SHA-256 + .bak + fog_slotN.bin)
│   │   ├── Scenes/                     # MainMenu.unity (Scene 0) & OpenWorld_Shinobi.unity (Scene 1)
│   │   ├── UI/                         # MainMenuController.cs & GameHUDAndMenusUI.cs (HP lag bar, số sát thương nổi 3D)
│   │   ├── VFX/                        # AnimeVFXLibrary.cs (12 hệ, Object Pool zero-GC) & VFXProceduralTextures.cs
│   │   └── World/                      # WorldRegionDatabase.cs, WorldChunkLoader.cs, WorldChunkStreamer.cs, WeatherAndDayNightManager.cs
│   ├── StreamingAssets/
│   │   ├── WorldChunks/                # 574 gói chunk 250m nén (.nchunk, quản lý qua Git LFS)
│   │   └── WorldData/                  # poi_unity.json (640 mốc), routes_unity.json (27 tuyến), colliders_unity.json (1.159 hộp)
│   ├── Characters/                     # Thư mục gốc 49 nhân vật (giữ nguyên làm bản sao lưu & cast phụ/NPC/Boss)
│   └── Map/                            # File nguồn konoha.blend & bộ xuất 13 vùng Authoring~/
├── Tools/
│   ├── HeroAuthoring/                  # Script Python & Blender 5.2.3 dựng Đội 7 & texture 2K
│   └── WorldAuthoring/                 # bake_unity_world_chunks.py chuyển GLB sang chunk streaming Unity
└── Docs/                               # Toàn bộ báo cáo & ảnh/video bằng chứng từ Giai đoạn 0 đến Giai đoạn 7
```

---

## 4. Vị Trí Lưu File Save & Cơ Chế An Toàn Dữ Liệu
- **Đường dẫn lưu trên Windows:**
  `%USERPROFILE%\AppData\LocalLow\ShinobiFanDev\Naruto Open World\Saves\`
- **Cấu trúc tệp trong thư mục `Saves/`:**
  - `save_slot1.json` .. `save_slot3.json` (+ bản sao lưu nguyên tử `.bak` kèm mã kiểm tra **SHA-256** — nếu file chính bị hỏng, game tự khôi phục từ `.bak` và thông báo rõ).
  - `fog_slot1.bin` .. `fog_slot3.bin` (+ `.bak`): Tệp nhị phân nén Deflate phiên bản `NFOG v1` lưu bản đồ sương `2048×2048` (~40–60 KB/file, **không dùng `PlayerPrefs`**).
  - `user_settings.json`: Lưu cấu hình đồ họa, âm lượng, độ khó, độ nhạy camera và trợ năng.

---

## 5. Hướng Dẫn Tự Mở Rộng (Thêm Nhân Vật / Làng / Nhiệm Vụ)
- **Thêm hoặc nâng cấp nhân vật:**
  1. Dựng model Humanoid trong Blender theo mẫu `Tools/HeroAuthoring/build_team7_heroes.py` (gồm LOD0/1/2 và 18 clip chuẩn), xuất FBX vào `Assets/Game/Characters/<Ten>Hero/`.
  2. Mở `Assets/Game/Resources/CharacterRosterDatabase.asset` trong Unity Inspector, thêm hoặc trỏ trường `prefab` tới prefab mới, điền `villageId`, `role`, `element` và `dialogueGroupId`.
- **Thêm vùng/làng hoặc cập nhật bản đồ:**
  1. Chỉnh sửa bản đồ trong `Assets/Map/Authoring~/`, xuất GLB mới vào `Assets/Map/Authoring~/exports/`.
  2. Chạy `python Tools/WorldAuthoring/bake_unity_world_chunks.py` để tự động cập nhật toàn bộ `.nchunk` & tọa độ Unity `+Z` Bắc.
  3. Khai báo vùng mới (tọa độ tâm, Fast Travel, Đài Quan Sát, thời tiết) trong `Assets/Game/World/WorldRegionDatabase.cs`.
- **Thêm nhiệm vụ mới:**
  - Mở `Assets/Game/Quests/QuestAndStoryManager.cs`, thêm 1 dòng `AddQuest(...)` trong `InitializeNewGameQuests()` (gắn `targetEnemyTag`, `targetWorldPos`, thưởng Ryo/XP, mở khóa nhân vật và `dialogueSequenceId`).

---

## 6. Báo Cáo Hiệu Năng & Tiến Trình Kiểm Chứng 8 Cổng (Gate 0 → Gate 7)
Tất cả các giai đoạn đã được kiểm chứng trên **bản build Windows64 độc lập** (Intel UHD Graphics, `1920×1080`, 0 lỗi Console):
- **Giai đoạn 0 (Tối ưu nền):** [Docs/Gate0_Performance_Report.md](Docs/Gate0_Performance_Report.md) — Nâng từ `19–21 FPS` lên `90–207 FPS` (Low) / `40–52 FPS` (Medium).
- **Giai đoạn 1 (Naruto 166cm chuẩn anime):** [Docs/Gate1_Hero_Naruto_Report.md](Docs/Gate1_Hero_Naruto_Report.md) — `58.5 FPS` Low, 65 xương, 12 blendshape, 18 clip, video MP4.
- **Giai đoạn 2 (Đội 7 + 49 NV + AI đội hình):** [Docs/Gate2_Team7_Cast_Report.md](Docs/Gate2_Team7_Cast_Report.md) — Sasuke 168 / Sakura 161 / Kakashi 181cm, `50.2 FPS` Low, 49/49 nhân vật, AI đội hình & tự hồi máu.
- **Giai đoạn 3 (Thế giới mở 4.000m, 13 làng, thời tiết):** [Docs/Gate3_OpenWorld_Report.md](Docs/Gate3_OpenWorld_Report.md) & [Bảng Tọa Độ Unity](Docs/Gate3_World_Coordinate_Table.md) — `41.7–56.6 FPS` khắp 8 vùng, VRAM `102.3 MB`, 100% liền mạch mặt đường Konoha–Suna / Kumo / Kiri.
- **Giai đoạn 4 (Bản đồ Fog of War 2048×2048 & Fast Travel):** [Docs/Gate4_FogOfWar_Report.md](Docs/Gate4_FogOfWar_Report.md) — Tối ban đầu, mở mềm không vuông, `46.5 FPS` khi chạy mở Fog, lưu nhị phân `48.9 KB`.
- **Giai đoạn 5 (Lối chơi 3C, Chiến đấu, Boss, NPC & 7 Chương Cốt Truyện):** [Docs/Gate5_Gameplay_Report.md](Docs/Gate5_Gameplay_Report.md) — Leo tường/đi trên nước/bơi, phản ứng nguyên tố, 7/7 chương chính → Kết thúc & Hậu Game + 5 hoạt động phụ.
- **Giai đoạn 6 (Menu Chính, 9 Tab UI, Kinh tế, Save `.bak`, Âm thanh gốc):** [Docs/Gate6_FullSystems_Report.md](Docs/Gate6_FullSystems_Report.md) — Kiểm chứng tự khôi phục file save bị hỏng thành công 100%.
- **Giai đoạn 7 (QA Tổng Thể & Phát Hành Release Win64):** [Docs/Gate7_QA_Release_Report.md](Docs/Gate7_QA_Release_Report.md) — Release `NarutoOpenWorld.exe` đạt `63.2–95.1 FPS` (1080p Intel UHD sau tối ưu mới nhất), `0` lỗi đỏ, `0` vật liệu hồng.
- **Bản Nâng Cấp Cảm Giác Chuyển Động & VFX Anime (Genshin-Style):** [Docs/AnimVFX_Upgrade_Report.md](Docs/AnimVFX_Upgrade_Report.md) & [Điều Tra Slow-Mo 0.25×](Docs/AnimVFX_Baseline_Audit.md) — Blend Tree + Foot IK + Look-At IK + Secondary Spring Bones, Input Buffer/Hitstop/Parry/Slash Trails, Thư viện VFX 12 hệ có Object Pool & video đối chiếu BEFORE/AFTER ([before_vs_after_side_by_side.mp4](Docs/AnimVFX_Evidence/before_vs_after_side_by_side.mp4)).

---

## 7. Hạn Chế Đã Biết & Phần Duy Nhất Còn Chờ (`TODO_SUBTITLE`)
- **Phần duy nhất chưa bật theo đúng yêu cầu dự án (`TODO_SUBTITLE`):** Chưa viết/hiển thị phụ đề lời thoại và chưa lồng tiếng kèm sub. Toàn bộ khung kỹ thuật (`DialogueRunner.cs`, `SubtitleUIEnabled = false`, 10 chuỗi `lineId`/`speakerId`, mã `dialogueGroupId` của 49 nhân vật) đã sẵn sàng để nối bảng sub ở giai đoạn sau.
- **Hạn chế đã biết (minh bạch):**
  - 4 nhân vật Đội 7 dùng model sculpt mới chuẩn anime 2K riêng; 45 nhân vật phụ/NPC/Boss còn lại dùng bộ prefab hiện hữu đã nén BC7 và đăng ký đầy đủ trong `CharacterRosterDatabase.asset` (có thể nâng cấp sculpt từng người về sau mà không phá save hay nhiệm vụ).
  - Các làng tập trung vào ngoại thất thế giới mở 4km kết nối liền mạch; nội thất nhà dân/hầm ngục nhiều tầng chưa xây sâu trong bản `1.0.0`.
