# Naruto Open World — Game Thế Giới Mở Anime (Unity URP • Windows64)

> **[Chơi Naruto Open World trên Windows](Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe)**. Giữ nguyên thư mục `NarutoOpenWorld_Data` bên cạnh tệp chạy. [Khám phá Làng Lá và quán mì](Docs/VillageLife/README.md).

**[Báo cáo nâng cấp toàn diện V9: Hiệu năng +28% FPS, 6 làng, Thử Thách F7 & Lò Rèn F8](Docs/Upgrade_V9/README.md)** · Đánh bại 6 thủ lĩnh làng kiếm Ryo, cường hóa chỉ số nhân vật và trải nghiệm âm thanh môi trường riêng từng làng.

**[Xem hiệu ứng và nghe thử chiêu thức](Docs/SkillQA/Impact/index.html)** · Bản Windows đã bỏ nhạc nền, có âm thanh môi trường riêng cho cả sáu làng. Vào **Cài đặt → Âm thanh & Camera** để chỉnh riêng tiếng chiêu thức. Không có giọng nói.

**[Đấu tập với 49 nhân vật và tra cứu phản chiêu](Docs/PhanCong.md)** · Nhấn **F6**, chọn đối thủ và đánh trúng một lần để xem họ kết ấn đáp trả. Dưới thanh máu đối thủ có đồng hồ hồi chiêu.

**[Xem kết ấn khi chơi E và Q](Docs/HandSeals/Casts.mp4)** · [Xem chậm Đội 7](Docs/HandSeals/Team7_HandSeals.mp4) · [Động tác và thời gian ra chiêu](Docs/HandSeals/README.md)

**[So sánh thể thuật, né và đỡ trước và sau nâng cấp](Docs/CombatQA/index.html)** · [Xem đòn phản kích](Docs/CombatQA/Counter.png) · [Xem cảnh báo chiêu diện rộng](Docs/CombatQA/Danger.png)

**[So sánh hiệu ứng Rasengan và Ảnh Phân Thân trước bản kết ấn](Docs/SkillQA/index.html)** · [Kiểm thử kỹ năng hiện tại](Docs/HandSeals/Win64.txt)

**[So sánh đồ họa trước và sau, xem cả sáu làng](Docs/AtmosphereQA/index.html)** · [Kết quả đo trên Intel UHD và cách kiểm thử](Docs/AtmosphereQA/README.md)

<details>
<summary>Tài liệu phát triển bản sáu làng trong Unity</summary>

Cảnh `Assets/Game/Scenes/VerticalSlice_KonohaNaruto.unity` chứa menu và cả sáu làng. [Xem trận đấu trước và sau](Docs/DuelQA/index.html) · [Cách đỡ và phản đòn](Docs/DuelQA/README.md) · [Xem chậm chuyển động](Docs/ActionQA/index.html) · [Các động tác và phím](Docs/ActionQA/README.md) · [So sánh hiệu ứng](Docs/VisualQA/index.html) · [Chỉnh độ nét và xem kiểm thử](Docs/VisualQA/README.md) · [So sánh kiến trúc](Docs/ArchitectureQA/index.html) · [Nguồn Blender và kiểm thử](Docs/ArchitectureQA/README.md).

</details>

> **Fan game cá nhân** phong cách anime stylized (Unity **2022.3.62f3** + URP **14.0.12** + Blender **5.2.3 LTS**). Toàn bộ nhân vật Đội 7, shader cel/nước/fog, chunk thế giới mở, biểu tượng game và hiệu ứng âm thanh đều được tự dựng hoặc tự tổng hợp, **không sao chép tài sản thương mại**.

---

## 1. Cách Mở & Chơi Ngay Bản Build Windows64 Độc Lập
1. Mở **`Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe`**.
2. Kiểm tra dòng **SÁU LÀNG** ở góc dưới menu **LÀNG LÁ KONOHA**. Chọn **BẮT ĐẦU** để xuất phát một mình ở cổng nam. Nếu đã có bản lưu, chọn **TIẾP TỤC**.
3. Trong **Cài đặt**, bạn có thể thay đổi độ nhạy camera, giảm rung, chỉnh âm lượng và chất lượng hiển thị.

Sau khi chỉnh sửa game, chạy `.\Tools\BuildAndTest.ps1` trong PowerShell tại thư mục dự án. Lệnh này dùng Unity 2022.3.62f3 để cập nhật cùng một bản Windows, kiểm tra giao diện, lưu game, di chuyển, va chạm, cửa, sáu làng và kỹ năng, rồi chụp 14 ảnh đối chiếu đồ họa. Báo cáo nằm trong `Logs/Release_*`. Nếu Unity được cài ở nơi khác, truyền đường dẫn tới Unity.exe qua tham số `-Unity`.

## 2. Điều khiển

[Xem màn hình đổi phím](Docs/ControlsQA/Keys.png) · [Xem ví dụ sau khi đổi phím và vị trí nút M](Docs/ControlsQA/CustomHUD.png)

Từ menu chính hoặc khi tạm dừng bằng **Esc**, mở **Cài đặt → Phím kỹ năng**. Bấm ô phím của một kỹ năng rồi nhấn chữ cái hoặc số mới. Nếu chọn phím của một kỹ năng khác, hai kỹ năng sẽ đổi phím cho nhau. Thay đổi có hiệu lực ngay và được lưu trên máy. Nhấn **Esc** để hủy thao tác đang chờ hoặc chọn **Đặt lại phím** để khôi phục bảy phím mặc định.

Các phím **W A S D**, **F G H** và **M** được dành cho di chuyển, tương tác và bản đồ. Khi gán phím số, **X** hay **V** cho một kỹ năng, game ưu tiên lựa chọn của bạn trên phím đó. **N0–N9** là các phím số ở cụm bên phải bàn phím.

Nhấn **M** để mở hoặc đóng bản đồ khi đang chơi hoặc tạm dừng. Bạn cũng có thể giữ **Alt trái** rồi bấm nút **M** ở góc dưới bên phải bản đồ nhỏ.

### Phím mặc định

| Phím | Thao tác |
| --- | --- |
| WASD hoặc mũi tên | Di chuyển theo hướng camera |
| Di chuột, lăn bánh xe | Xoay, thu phóng camera |
| Alt trái hoặc Caps Lock | Đi bộ hoặc bật tắt chế độ đi bộ |
| Shift trái | Chạy nhanh, giữ hướng vào tường để leo |
| Space, C | Nhảy hoặc nhảy kép, lướt né |
| F, M, Esc | Mở cửa khi có lời nhắc, bản đồ, tạm dừng |
| F5 | Lưu nhanh hành trình |
| F6 | Chọn, đổi hoặc dừng đấu tập |
| F7 | Mở bảng Thử Thách Lục Đại Nhẫn Thôn (6 thủ lĩnh làng) |
| F8 | Mở Lò Rèn & Nâng Cấp Nhẫn Giả (hoặc bấm G trước cửa hàng nhẫn cụ) |
| Esc → Về cổng làng | Trở lại điểm dịch chuyển của làng hiện tại nếu bị kẹt |
| G tại quầy Ichiraku, H | Mua mì với giá 120 Ryo, ăn một phần để hồi tối đa 450 HP |
| Chuột trái hoặc J, K, R | Đánh thường, đánh nặng, ném kunai |
| T hoặc Ctrl trái | Đỡ và phản đòn |
| K trong 1,15 giây sau khi đỡ hoặc né chuẩn | Đá phản kích một lần, không tốn thể lực. Sát thương cơ bản bằng 2,4 lần sức tấn công. |
| Tab hoặc chuột giữa | Khóa hoặc bỏ khóa mục tiêu |
| E, Q | Rasengan, Ảnh Phân Thân |

Nhấn E hoặc Q một lần để nhân vật tự kết ấn. Khung cận cảnh bên trái cho thấy hai bàn tay đổi thế trong khi bạn vẫn quan sát được đối thủ. Nếu bị đánh trúng hoặc lướt né trước lúc phát chiêu, nhân vật dừng kết ấn. Chakra đã tiêu và thời gian hồi chiêu vẫn được tính từ lúc bấm phím.

Khi thấy ba vệt đỏ tụ vào tay đối thủ, chuẩn bị đỡ hoặc né. Với chiêu diện rộng, vòng đỏ ngoài cùng đánh dấu ranh giới và vòng sáng bên trong lan ra theo thời gian. Khi phòng thủ thành công đúng lúc, thanh vàng dưới lời nhắc **K** đếm thời gian phản kích còn lại. Đá quét thường vẫn tốn 20 thể lực.

Chạy `.\Tools\BuildAndTest.ps1 -CombatQA` để kiểm tra thêm chuyển động và giao chiến. Mỗi bài ghi 270 ảnh trong thư mục `Action` hoặc `Duel` của lần chạy. Phần kiểm tra bổ sung sau video đối đầu ghi riêng ảnh chiêu diện rộng và cú đá phản kích.

[Xem hướng dẫn di chuyển](Docs/TraversalQA/README.md) · [Kiểm tra kiến trúc](Docs/ArchitectureQA/README.md)

---

## 3. Cấu Trúc Project Unity & Source Blender
```text
Naruto/
├── Assets/
│   ├── Editor/                         # Bộ công cụ import, build & QA tự động (Gate 0 → Gate 7)
│   ├── Game/
│   │   ├── Animation/                  # ShinobiAnimationRigController (IK/BlendTree), SecondaryMotion & CastOrganicMotionBridge (49 NV)
│   │   ├── Audio/                      # GameAudioManager.cs (tiếng ra chiêu, va chạm và môi trường)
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
│   │   ├── Scenes/                     # VerticalSlice_KonohaNaruto.unity chứa menu và sáu làng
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

## 4. Lưu hành trình trong bản Windows

Nhấn **F5** hoặc chọn **Esc → Lưu hành trình**. Game tự lưu sau mỗi 60 giây khi Naruto ở trên mặt đất và ngoài giao tranh, sau khi dịch chuyển bằng bản đồ, khi về menu chính và khi thoát bình thường. Game giữ một hành trình và một bản dự phòng. Khi mở lại, menu hiển thị làng và thời điểm lưu.

Game lưu vị trí, hướng nhìn của Naruto, HP, chakra, thể lực, thời gian hồi chiêu, Ryo, số phần mì và mốc bản đồ. Nếu đang ở trong nhà, trên không, dưới nước, trong giao tranh hoặc chỗ đứng bị chắn, game đưa Naruto về cổng làng khi tải lại. Cửa và đối thủ được khởi tạo lại khi mở game.

Tệp `six_villages.json` và bản dự phòng `six_villages.json.bak` nằm trong `%USERPROFILE%\AppData\LocalLow\ShinobiFanDev\Naruto Open World\Saves`.

### Dữ liệu chiến dịch cũ

Các tệp dưới đây thuộc cảnh OpenWorld_Shinobi. Bản sáu làng dùng bản đồ và menu riêng, chưa tải được các ô lưu của chiến dịch cũ.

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
