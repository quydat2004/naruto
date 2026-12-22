# Naruto Open-World Anime (Fan Prototype — Unity URP + Blender)

Dự án fan game cá nhân thể loại hành động thế giới mở anime stylized (phong cách tham chiếu Genshin Impact) xây dựng bằng **Unity 2022.3.62f3 (URP 14.0.12)** và **Blender 5.2.3 LTS**, nhắm tới bản build độc lập **Windows64**.

> **Lưu ý phạm vi**: Toàn bộ hệ thống game được thi công theo từng cổng kiểm chứng (Giai đoạn 0 → 7). Phần duy nhất chừa lại cho giai đoạn cuối là **phụ đề/sub hội thoại & lồng tiếng kèm sub** (`TODO_SUBTITLE`).

---

## 1. Tiến độ theo cổng (Gates)

| Giai đoạn | Nội dung | Trạng thái | Báo cáo / Tài liệu |
|---|---|---|---|
| **Gate 0 (Nền tảng URP)** | Bật URP toàn cục, nén 63/63 texture BC7, sửa `InkForward`/C#, AudioListener, build Win64 | **Hoàn tất** | Commit `74a3d9f` |
| **Giai đoạn 0 (Tối ưu & Chuẩn đo)** | 3 mức chất lượng Thấp/Trung bình/Cao, `Leaf/StreetLit`, bóng 1 mặt, đo chuẩn Win64 30s+60s đạt **>140–200 FPS** trên Intel UHD | **Hoàn tất** | [Gate0_Performance_Report.md](Docs/Gate0_Performance_Report.md) |
| **Giai đoạn 1** | Dựng lại Naruto Shippuden 166cm mẫu chuẩn anime trong Blender + shader cel/SDF + animation (chờ duyệt) | Tiếp theo | — |
| **Giai đoạn 2** | Đội 7 (Sasuke 168 / Sakura 161 / Kakashi 181) & nâng cấp 49 nhân vật + hệ thống đổi đội 4 người | Chờ Gate 1 | — |
| **Giai đoạn 3** | Thế giới mở 4.000×4.000m (Konoha trung tâm + các làng, chunk 250m, LOD, đường liên thông, thời tiết) | Chờ Gate 2 | — |
| **Giai đoạn 4** | Bản đồ khám phá Fog of War (texture 2048×2048, lưu nhị phân, world map phím M, fast travel) | Chờ Gate 3 | — |
| **Giai đoạn 5** | Lối chơi cốt lõi (di chuyển ninja, chiến đấu, AI kẻ địch/boss, NPC, nhiệm vụ chính/phụ, cutscene không sub) | Chờ Gate 4 | — |
| **Giai đoạn 6** | Hệ thống game hoàn chỉnh (Menu, kinh tế ryo, kỹ năng, Save/Load nhiều slot, Cài đặt, Âm thanh) | Chờ Gate 5 | — |
| **Giai đoạn 7** | QA tổng thể, cân bằng, tối ưu build Windows64 độc lập & bàn giao | Chờ Gate 6 | — |

---

## 2. Cấu trúc thư mục dự án

```text
Naruto/
├── Assets/
│   ├── Characters/              # 49 nhân vật (FBX, Prefab, Controller, Texture BC7, Scene thử)
│   │   ├── Shared/              # InkAndSun.shader, LeafActor.cs, LeafStage.cs, Team7.unity, Konoha11.unity
│   │   └── README.md            # Bảng tổng hợp 49 nhân vật & phím thử hiện tại
│   ├── Editor/
│   │   ├── Gate0Verification.cs # Kiểm định cấu hình URP/BC7/Build
│   │   └── Gate0PerfTools.cs    # Tạo preset Low/Medium/High, tối ưu bóng & build Windows64 benchmark
│   ├── Game/
│   │   ├── Benchmark/           # Gate0BenchmarkRunner.cs (chỉ chạy khi có cờ -gate0-bench)
│   │   ├── Core/                # GraphicsQualityConfig.cs, GraphicsQualityManager.cs
│   │   ├── Rendering/
│   │   │   ├── Presets/         # URP_Low.asset, URP_Medium.asset, URP_High.asset
│   │   │   └── Shaders/         # LeafStreetLit.shader (shader nhẹ 1 mặt cho phố/môi trường)
│   │   └── Resources/           # GraphicsQualityConfig.asset
│   └── Map/                     # konoha.blend (Git LFS), Data/ (poi.json, routes.json), UI/minimap.png
├── Docs/
│   ├── Gate0_Performance_Report.md
│   └── Gate0_Evidence/          # Ảnh chụp thật từ bản build Windows64
├── Packages/                    # URP 14.0.12, TMP, Timeline, Unity MCP
└── ProjectSettings/             # QualitySettings (3 mức Low/Medium/High), GraphicsSettings (URP toàn cục)
```

> Các thư mục `Assets/**/Authoring~/` và `Assets/Characters/Studio~/` chứa file nguồn Blender & lab sản xuất (có hậu tố `~` nên Unity và Git tự bỏ qua để giữ repo nhẹ).

---

## 3. Cách mở, build và chạy lại chuẩn đo Giai đoạn 0

### Mở trong Unity
1. Cài **Unity 2022.3.62f3** (kèm module Windows Build Support) và **Git LFS** (`git lfs pull` để tải `Assets/Map/konoha.blend`).
2. Mở thư mục dự án bằng Unity Hub.
3. Mở `Assets/Characters/Naruto/Konoha_Naruto.unity` hoặc `Assets/Characters/Shared/Team7.unity` và nhấn **Play**.

### Áp dụng cấu hình tối ưu & Build Windows64 từ Menu Unity
- `Tools → Naruto → Gate 0 Perf - 1. Apply Quality Tiers & Optimizations`: đồng bộ 3 mức chất lượng `Low / Medium / High`, shader đường phố và bóng 1 mặt.
- `Tools → Naruto → Gate 0 Perf - Build Optimized Windows64 (Dev + Release)`: xuất bản build vào `Builds/Gate0_Optimized_Dev/` và `Builds/Gate0_Optimized_Release/`.

### Chạy chuẩn đo tự động (30s warm-up + 60s measure, Windows64)
Bản build chơi bình thường khi mở trực tiếp file `.exe`. Để chạy đo chuẩn tự động:

```powershell
.\Builds\Gate0_Optimized_Dev\Naruto_Gate0_Dev.exe `
  -gate0-bench `
  -bench-mode=presets `
  -bench-scenes=Konoha_Naruto,Team7 `
  -bench-presets=0,1,2 `
  -bench-warmup=30 `
  -bench-measure=60 `
  -bench-width=1920 `
  -bench-height=1080 `
  -bench-fullscreen=0 `
  -bench-out="_Backups/Gate0_Perf/repro_1080p"
```

Kết quả xuất ra dạng `benchmark_presets.json` (kèm danh sách Top 20 mesh nặng nhất), `benchmark_presets.csv` và ảnh chụp PNG từng cấu hình.
