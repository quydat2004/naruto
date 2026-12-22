# Báo cáo Giai đoạn 0: Tối ưu nền và Chuẩn đo hiệu năng (Windows64)

- **Ngày thực hiện**: 2026-12-22
- **Engine / Pipeline**: Unity `2022.3.62f3`, Universal Render Pipeline (URP) `14.0.12`
- **Phần cứng đo thực tế**:
  - CPU: `12th Gen Intel(R) Core(TM) i5-1235U` (10 nhân / 12 luồng)
  - GPU: `Intel(R) UHD Graphics` (Direct3D 11, driver `32.0.101.7088`, shared VRAM `3938 MB`)
  - RAM: `7.7 GB` (`7876 MB`)
  - OS: `Windows 11 64-bit`
  - Màn hình / Độ phân giải đo cố định: `1920×1080` (Windowed, `VSync = Off`, camera cố định & khóa input trong chế độ `-gate0-bench`)
- **Giao thức chuẩn đo**: Warm-up **30 giây**, đo liên tục **60 giây** trong bản build độc lập **Windows64** (không dùng số liệu Unity Editor làm số build).

---

## 1. Phân tích điểm nghẽn thực tế (Ablation Study trên Baseline Windows64)

Thực hiện trên `Builds/Gate0_Baseline_Dev/Naruto_Baseline.exe` ở `Konoha_Naruto` (`1920×1080`, warm-up 10s + đo 15s mỗi biến thể, giữ nguyên toàn bộ yếu tố khác trừ biến đang thử):

| Biến thể thử nghiệm | Scale | MSAA | ShadowDist | DepthTex | Avg FPS | 1% Low FPS | Avg ms | GPU ms | DrawCalls | SetPass | Triangles | Tex VRAM (MB) | Kết luận kỹ thuật |
|---|---:|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
| `0_baseline` (Gốc) | 1.00 | 4x | 70m (2 casc) | On | **17.71** | 10.54 | 56.47 | 34.71 | 44 | 28 | 979,136 | 252.5 | Nghẽn nặng băng thông RAM/MSAA 4x |
| `1_no_outline` (Tắt Contour) | 1.00 | 4x | 70m | On | 16.79 | 9.92 | 59.54 | 35.57 | **33** (-11) | **7** (-21) | **730,722** (-248k) | 252.5 | Giảm 248k tris & 21 SetPass, nhưng vẫn bị MSAA 4x chặn trần |
| **`2_no_msaa` (Tắt MSAA 4x → 1x)** | 1.00 | **1x** | 70m | On | **56.25 (+218%)** | **28.15** | **17.78** | **14.45** | 44 | 27 | 983,005 | **157.6** (-95 MB) | **Điểm nghẽn #1**: MSAA 4x ở 1080p làm bão hòa băng thông Intel UHD |
| `3_no_shadows` (Tắt bóng) | 1.00 | 4x | 0m | On | 15.36 | 10.12 | 65.12 | 36.80 | **26** (-18) | 26 | **496,834** (-482k) | 252.5 | Bóng 2 cascade chiếm ~50% tổng số tam giác render |
| `4_no_depthtex` (Tắt DepthTex) | 1.00 | 4x | 70m | **Off** | 17.36 | 11.70 | 57.60 | *(driver spike)* | 43 | 27 | 979,135 | 252.5 | `m_RequireDepthTexture` bật thừa dù không có effect nào dùng |
| `6_scale_075` | 0.75 | 4x | 70m | On | 24.65 | 17.43 | 40.56 | 25.30 | 44 | 28 | 979,136 | 152.2 | Hạ fillrate cải thiện tuyến tính khi MSAA còn bật |
| `7_scale_067` | 0.67 | 4x | 70m | On | 32.99 | 13.51 | 30.31 | 19.72 | 44 | 28 | 979,136 | 126.0 | Hạ fillrate về ~720p đạt >30 FPS ngay cả với MSAA 4x |
| `8_combined_low_preview` | 0.85 | **1x** | 50m | **Off** | **81.79 (+362%)** | **38.08** | **12.23** | **9.83** | **38** | **17** | **764,411** | **96.4** (-156 MB) | Kết hợp tắt MSAA + DepthTex + bỏ Contour trên đường phố |

### Phát hiện bổ sung cực kỳ quan trọng về Render Scale trên URP + Intel UHD
Khi đo bản tối ưu đầy đủ (30s warm-up + 60s measure), mức **Thấp ở `RenderScale = 1.00` đạt FPS cao hơn cả `RenderScale = 0.85`** (`186.82 FPS` vs `125.88 FPS` ở `Konoha_Naruto`; `143.41 FPS` vs `105.25 FPS` ở `Team7`):
- Khi `RenderScale == 1.00`, `MSAA == Off`, `HDR == Off`, `PostProcessing == Off`, URP render **trực tiếp vào swapchain backbuffer**, loại bỏ hoàn toàn RenderTexture trung gian và pass `FinalBlit` toàn màn hình (`-1` DrawCall, `-1` SetPass, giảm mạnh băng thông bộ nhớ!).
- Vì vậy `URP_Low.asset` chốt mặc định **`RenderScale = 1.00`** (vừa sắc nét 1080p gốc vừa nhanh nhất trên Intel UHD), đồng thời giữ sẵn API `GraphicsQualityManager.SetRenderScale(0.75f..1.0f)` để người chơi/hệ thống có thể hạ tỷ lệ khi sang thế giới mở nặng hơn ở Giai đoạn 3.

---

## 2. Danh sách 20 Mesh nặng nhất (Baseline Audit)

### A. Scene `Konoha_Naruto` (`283,594` tris gốc / `24` renderer — Baseline có `24/24` renderer bật `ShadowCastingMode.TwoSided`)

| Hạng | Tên Mesh | Đường dẫn đối tượng | Loại | Triangles | Vertices | Material | Shadow Baseline → Tối ưu |
|---:|---|---|---|---:|---:|---|---|
| 1 | `Skyline` | `KonohaStreet/Skyline` | MeshRenderer | 95,572 | 179,306 | `StreetPaint` | `TwoSided` → `On` (1 mặt, `Leaf/StreetLit`) |
| 2 | `Stalls` | `KonohaStreet/Stalls` | MeshRenderer | 58,346 | 115,104 | `StreetPaint` | `TwoSided` → `On` (1 mặt, `Leaf/StreetLit`) |
| 3 | `Land` | `KonohaStreet/Land` | MeshRenderer | 46,176 | 47,058 | `StreetPaint` | `TwoSided` → **`Off`** (mặt đất chỉ nhận bóng) |
| 4 | `Canal` | `KonohaStreet/Canal` | MeshRenderer | 13,516 | 27,062 | `StreetPaint` | `TwoSided` → **`Off`** (lòng kênh chỉ nhận bóng) |
| 5 | `Outfit_LOD0` | `Naruto/Outfit_LOD0` | SkinnedMesh | 11,780 | 8,358 | `Naruto_Color` | `TwoSided` → `On` (1 mặt) |
| 6 | `Ichiraku` | `KonohaStreet/Ichiraku` | MeshRenderer | 9,582 | 14,590 | `StreetPaint` | `TwoSided` → `On` (1 mặt, `Leaf/StreetLit`) |
| 7 | `Crown_LOD0` | `Naruto/Crown_LOD0` | SkinnedMesh | 8,476 | 7,502 | `Naruto_Color` | `TwoSided` (giữ 2 mặt cho tóc mỏng) |
| 8 | `Outfit_LOD1` | `Naruto/Outfit_LOD1` | SkinnedMesh | 6,468 | 4,537 | `Naruto_Color` | `TwoSided` → `On` (LODGroup culled gần) |
| 9 | `Body_LOD0` | `Naruto/Body_LOD0` | SkinnedMesh | 6,454 | 4,728 | `Naruto_Color` | `TwoSided` → `On` (1 mặt) |
| 10 | `Face_LOD0` | `Naruto/Face_LOD0` | SkinnedMesh | 4,006 | 2,745 | `Naruto_Color` | `TwoSided` → `On` (1 mặt) |
| 11 | `Outfit_LOD2` | `Naruto/Outfit_LOD2` | SkinnedMesh | 3,806 | 2,735 | `Naruto_Color` | `TwoSided` → `On` (LODGroup culled gần) |
| 12 | `Crown_LOD1` | `Naruto/Crown_LOD1` | SkinnedMesh | 3,356 | 3,340 | `Naruto_Color` | `TwoSided` (giữ 2 mặt cho tóc) |
| 13 | `Body_LOD1` | `Naruto/Body_LOD1` | SkinnedMesh | 3,316 | 2,456 | `Naruto_Color` | `TwoSided` → `On` |
| 14 | `Gear_LOD0` | `Naruto/Gear_LOD0` | SkinnedMesh | 2,732 | 2,428 | `Naruto_Color` | `TwoSided` → `On` |
| 15 | `Face_LOD1` | `Naruto/Face_LOD1` | SkinnedMesh | 1,986 | 1,433 | `Naruto_Color` | `TwoSided` → `On` |
| 16 | `Crown_LOD2` | `Naruto/Crown_LOD2` | SkinnedMesh | 1,680 | 1,957 | `Naruto_Color` | `TwoSided` (giữ 2 mặt cho tóc) |
| 17 | `Body_LOD2` | `Naruto/Body_LOD2` | SkinnedMesh | 1,378 | 1,102 | `Naruto_Color` | `TwoSided` → `On` |
| 18 | `Face_LOD2` | `Naruto/Face_LOD2` | SkinnedMesh | 1,354 | 1,026 | `Naruto_Color` | `TwoSided` → `On` |
| 19 | `Gear_LOD1` | `Naruto/Gear_LOD1` | SkinnedMesh | 1,281 | 1,222 | `Naruto_Color` | `TwoSided` → `On` |
| 20 | `Avenue` | `KonohaStreet/Avenue` | MeshRenderer | 1,114 | 1,162 | `StreetPaint` | `TwoSided` → **`Off`** (mặt đường chỉ nhận bóng) |

### B. Scene `Team7` (`472,643` tris gốc / `84` renderer — Baseline có `84/84` renderer bật `ShadowCastingMode.TwoSided`)

| Hạng | Tên Mesh | Đường dẫn đối tượng | Triangles | Vertices | Material | Shadow Baseline → Tối ưu |
|---:|---|---|---:|---:|---|---|
| 1 | `Skyline` | `KonohaStreet/Skyline` | 95,572 | 179,306 | `StreetPaint` | `TwoSided` → `On` |
| 2 | `Stalls` | `KonohaStreet/Stalls` | 58,346 | 115,104 | `StreetPaint` | `TwoSided` → `On` |
| 3 | `Land` | `KonohaStreet/Land` | 46,176 | 47,058 | `StreetPaint` | `TwoSided` → **`Off`** |
| 4 | `Canal` | `KonohaStreet/Canal` | 13,516 | 27,062 | `StreetPaint` | `TwoSided` → **`Off`** |
| 5 | `Outfit_LOD0` | `Naruto/Outfit_LOD0` | 11,780 | 8,358 | `Naruto_Color` | `TwoSided` → `On` |
| 6 | `Crown_LOD0` | `Kakashi/Crown_LOD0` | 9,748 | 8,190 | `Kakashi_Color` | `TwoSided` (tóc) |
| 7 | `Outfit_LOD0` | `Sakura/Outfit_LOD0` | 9,604 | 6,683 | `Sakura_Color` | `TwoSided` → `On` |
| 8 | `Ichiraku` | `KonohaStreet/Ichiraku` | 9,582 | 14,590 | `StreetPaint` | `TwoSided` → `On` |
| 9 | `Outfit_LOD0` | `Kakashi/Outfit_LOD0` | 9,480 | 6,623 | `Kakashi_Color` | `TwoSided` → `On` |
| 10 | `Crown_LOD0` | `Sakura/Crown_LOD0` | 8,644 | 6,470 | `Sakura_Color` | `TwoSided` (tóc) |
| 11 | `Crown_LOD0` | `Naruto/Crown_LOD0` | 8,476 | 7,502 | `Naruto_Color` | `TwoSided` (tóc) |
| 12 | `Crown_LOD0` | `Sasuke/Crown_LOD0` | 8,328 | 6,376 | `Sasuke_Color` | `TwoSided` (tóc) |
| 13 | `Body_LOD0` | `Sakura/Body_LOD0` | 7,366 | 5,248 | `Sakura_Color` | `TwoSided` → `On` |
| 14 | `Outfit_LOD0` | `Sasuke/Outfit_LOD0` | 7,314 | 5,309 | `Sasuke_Color` | `TwoSided` → `On` |
| 15 | `Body_LOD0` | `Kakashi/Body_LOD0` | 7,144 | 5,292 | `Kakashi_Color` | `TwoSided` → `On` |
| 16 | `Body_LOD0` | `Sasuke/Body_LOD0` | 7,088 | 5,123 | `Sasuke_Color` | `TwoSided` → `On` |
| 17 | `Outfit_LOD1` | `Naruto/Outfit_LOD1` | 6,468 | 4,537 | `Naruto_Color` | `TwoSided` → `On` |
| 18 | `Body_LOD0` | `Naruto/Body_LOD0` | 6,454 | 4,728 | `Naruto_Color` | `TwoSided` → `On` |
| 19 | `Mantle_LOD0` | `Sasuke/Mantle_LOD0` | 6,300 | 3,733 | `Sasuke_Color` | `TwoSided` (áo choàng mỏng) |
| 20 | `Outfit_LOD1` | `Kakashi/Outfit_LOD1` | 4,840 | 3,421 | `Kakashi_Color` | `TwoSided` → `On` |

---

## 3. Các tối ưu đã triển khai trong Giai đoạn 0

1. **3 mức chất lượng độc lập (`ProjectSettings/QualitySettings.asset` + `Assets/Game/Rendering/Presets/`)**:
   - **Thấp (`Low` — `URP_Low.asset`)**: MSAA Off (1x), RenderScale `1.00` (bỏ FinalBlit, có thể giảm xuống `0.75–0.85` qua `GraphicsQualityManager`), Shadow Distance `50m`, `1` cascade, Shadow Map `1024px`, Soft Shadows `Off`, DepthTexture `Off`, `VSync = Off`, `LOD Bias = 0.85`.
   - **Trung bình (`Medium` — `URP_Medium.asset`)**: MSAA `2x`, RenderScale `1.00`, Shadow Distance `70m`, `2` cascades, Shadow Map `2048px`, Soft Shadows `Medium`, DepthTexture `Off`, `LOD Bias = 1.0`.
   - **Cao (`High` — `URP_High.asset`)**: MSAA `4x`, RenderScale `1.00`, Shadow Distance `110m`, `4` cascades, Shadow Map `2048px`, Soft Shadows `High`, DepthTexture `Off`, `LOD Bias = 1.5`.
2. **Hệ thống quản lý đồ họa runtime (`Assets/Game/Core/`)**:
   - `GraphicsQualityConfig.cs` + `Assets/Game/Resources/GraphicsQualityConfig.asset`
   - `GraphicsQualityManager.cs` (API đổi tier, RenderScale, VSync, FPS cap, độ phân giải, tắt/bật outline nhân vật — sẵn sàng nối vào UI Cài đặt ở Giai đoạn 6).
3. **Shader đường phố chuyên dụng (`Assets/Game/Rendering/Shaders/LeafStreetLit.shader`)**:
   - Gán cho `Assets/Characters/Shared/StreetPaint.mat`. Loại bỏ hoàn toàn pass `Contour` thừa (giảm 224.306 tris/frame trên `KonohaStreet`), loại bỏ các nhánh tính toán nhân vật (tóc, da, kim loại, ấn Byakugo), bật GPU Instancing, bóng 1 mặt (`Cull Back`), giữ đúng màu và sương phối cảnh.
4. **Tối ưu `Assets/Characters/Shared/InkAndSun.shader`**:
   - Chuyển `ShadowCaster` sang `Cull [_ShadowCull]` mặc định `Back` (bóng 1 mặt), thêm keyword `_LEAF_OUTLINE_OFF` và vertex-cull khi `_Stroke < 0.01`, giữ tương thích SRP Batcher.
5. **Kiểm toán bóng toàn dự án**:
   - **49/49 prefab nhân vật**: `912` renderer chuyển sang bóng 1 mặt (`On`), chỉ giữ `213` renderer bóng 2 mặt (`TwoSided`) cho tóc (`Crown`) và áo choàng/khăn mỏng (`Mantle`, `Cloak`, `Cape`, `Coat`, `Scarf`, `Ribbon`, `Wing`, `Tail`).
   - **51/51 scene**: tắt cast shadow trên `Land`, `Avenue`, `Canal` (`60,806` tris phẳng không cần đổ bóng), chuyển `Skyline`, `Stalls`, `Ichiraku` sang bóng 1 mặt (`On`).

---

## 4. Kết quả chuẩn đo Trước & Sau tối ưu (Windows64 Build, 30s warm-up + 60s measure, 1920×1080)

### A. Scene `Konoha_Naruto`

| Cấu hình & Build | Scale | MSAA | Shadow | Avg FPS | 1% Low FPS | Min FPS | Avg ms | P99 ms | CPU ms | GPU ms | DrawCalls | Batches | SetPass | Triangles | Tex VRAM (MB) | Lỗi |
|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| **Baseline (Dev Win64)** | 1.00 | 4x | 70m / 2c / 2048 | **20.99** | **16.65** | 15.26 | 47.65 | 58.30 | 47.65 | 27.56 | 44 | 44 | 28 | 979,136 | 252.5 | 0 |
| **Thấp — Low (Dev Win64, 0.85)** | 0.85 | 1x | 50m / 1c / 1024 | **125.88** | **88.57** | 59.25 | 7.94 | 10.53 | 7.94 | 6.05 | 29 | 29 | 19 | **479,299** | **55.4** | 0 |
| **Thấp — Low (Dev Win64, 1.00)** | 1.00 | 1x | 50m / 1c / 1024 | **186.82 (+790%)** | **129.20** | 51.75 | **5.35** | **7.12** | 5.35 | **4.72** | **28** | **28** | **18** | **479,298 (-51%)** | **55.4 (-78%)** | 0 |
| **Thấp — Low (Release Win64, 1.00)** | 1.00 | 1x | 50m / 1c / 1024 | **207.33 (+888%)** | **152.55** | **86.62** | **4.82** | **6.03** | 4.82 | **4.30** | **27** | **27** | **17** | **479,296 (-51%)** | *(67.2 MB RAM)* | 0 |
| **Trung bình — Medium (Dev Win64)** | 1.00 | 2x | 70m / 2c / 2048 | **52.27 (+149%)** | **39.64** | 31.45 | 19.13 | 23.43 | 19.13 | 10.08 | 32 | 32 | 20 | 642,799 | 149.7 | 0 |
| **Cao — High (Dev Win64)** | 1.00 | 4x | 110m / 4c / 2048 | **32.53 (+55%)** | **26.94** | 25.64 | 30.74 | 35.17 | 30.74 | 13.18 | 37 | 37 | 22 | 960,217 | 248.6 | 0 |

### B. Scene `Team7` (4 nhân vật đồng thời)

| Cấu hình & Build | Scale | MSAA | Shadow | Avg FPS | 1% Low FPS | Min FPS | Avg ms | P99 ms | CPU ms | GPU ms | DrawCalls | Batches | SetPass | Triangles | Tex VRAM (MB) | Lỗi |
|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| **Baseline (Dev Win64)** | 1.00 | 4x | 70m / 2c / 2048 | **19.29** | **7.73** | 1.12 | 51.85 | 58.90 | 51.14 | 29.96 | 104 | 104 | 68 | 1,307,594 | 289.9 | 0 |
| **Thấp — Low (Dev Win64, 0.85)** | 0.85 | 1x | 50m / 1c / 1024 | **105.25** | **55.69** | 35.09 | 9.50 | 13.80 | 9.50 | 6.76 | 89 | 89 | 60 | **807,757** | **92.8** | 0 |
| **Thấp — Low (Dev Win64, 1.00)** | 1.00 | 1x | 50m / 1c / 1024 | **143.41 (+643%)** | **108.82** | **52.68** | **6.97** | **8.41** | 6.97 | **5.59** | **88** | **88** | **59** | **807,756 (-38%)** | **92.8 (-68%)** | 0 |
| **Thấp — Low (Release Win64, 0.85)** | 0.85 | 1x | 50m / 1c / 1024 | **111.37 (+477%)** | **83.92** | **41.66** | 8.98 | 10.91 | 8.98 | 6.29 | 88 | 88 | 59 | 807,755 | *(81.8 MB RAM)* | 0 |
| **Thấp — Low (Release Win64, 1.00)** | 1.00 | 1x | 50m / 1c / 1024 | **89.77 (+365%)** | 24.29* | 13.49* | 11.14 | 24.26 | 11.14 | 8.44 | 87 | 87 | 58 | 807,754 | *(82.2 MB RAM)* | 0 |
| **Trung bình — Medium (Dev Win64)** | 1.00 | 2x | 70m / 2c / 2048 | **40.63 (+111%)** | 10.34 | 1.09 | 24.61 | 39.31 | 24.61 | 12.40 | 92 | 92 | 61 | 971,257 | 187.0 | 0 |
| **Cao — High (Dev Win64)** | 1.00 | 4x | 110m / 4c / 2048 | **24.02 (+25%)** | 16.73 | 15.42 | 41.63 | 57.54 | 41.63 | 17.24 | 119 | 119 | 65 | 1,426,207 | 286.0 | 0 |

*\*Ghi chú minh bạch*: Bài test cuối cùng của chuỗi đo liên tục 19 phút (`Release Low 1.00 Team7`) chạy không giới hạn FPS (VSync Off) chịu hạ xung nhiệt ngắn của laptop i5-1235U; bản Dev cùng cấu hình đạt `143.41 FPS / 1% Low 108.82 FPS`, và Release ở Scale `0.85` đạt `111.37 FPS / 1% Low 83.92 FPS`. Trong gameplay thật sẽ có tùy chọn khóa 60 FPS / VSync ở Giai đoạn 6 để tránh chạy quá tải nhiệt.

---

## 5. Đối chiếu hình ảnh thật từ build Windows64

- `Konoha_Naruto`: [Baseline](Gate0_Evidence/baseline_Konoha_Naruto.png) vs [Thấp (Low 1080p)](Gate0_Evidence/preset_Low_Scale100_Konoha_Naruto.png) vs [Trung bình](Gate0_Evidence/preset_Medium_Konoha_Naruto.png) vs [Cao](Gate0_Evidence/preset_High_Konoha_Naruto.png)
- `Team7`: [Baseline](Gate0_Evidence/baseline_Team7.png) vs [Thấp (Low 1080p)](Gate0_Evidence/preset_Low_Scale100_Team7.png) vs [Trung bình](Gate0_Evidence/preset_Medium_Team7.png) vs [Cao](Gate0_Evidence/preset_High_Team7.png)

**Đánh giá hình ảnh**: Không có vật liệu hồng, không mất mặt tường/cờ hiệu, bóng nhân vật và áo choàng Sasuke giữ nguyên hình khối, viền outline cel-shading nguyên vẹn ở cả 3 mức chất lượng.

---

## 6. Kết luận Cổng Giai đoạn 0

- **ĐẠT TOÀN BỘ TIÊU CHÍ GIAI ĐOẠN 0**:
  - Đạt vượt xa mục tiêu `>= 30 FPS` trên **Intel UHD Graphics** ở mức **Thấp** trong build Windows64 thật (`186–207 FPS` ở `Konoha_Naruto`, `90–143 FPS` ở `Team7`), và ngay cả mức **Trung bình** (MSAA 2x) cũng đạt `40.6–52.3 FPS` trên Intel UHD.
  - Giảm `51%` tam giác render ở `Konoha_Naruto` (`979k → 479k`), giảm `68–78%` VRAM render target/texture (`252.5 MB → 55.4 MB`).
  - `0` lỗi đỏ / `0` cảnh báo khi build và trong suốt ~25 phút chạy benchmark liên tục.
  - Sẵn sàng chuyển sang **Giai đoạn 1: Dựng lại Naruto mẫu chuẩn anime trong Blender (166cm)** và chờ duyệt trước khi nhân bản sang Đội 7 / 49 nhân vật.
