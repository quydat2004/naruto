# Nâng Cấp Toàn Diện V9 — Hiệu Năng, 6 Làng, Âm Thanh Môi Trường, Thử Thách & Lò Rèn

Bản nâng cấp này cải thiện đồng bộ 5 trụ cột chính trên bản Windows 64-bit (`VerticalSlice_KonohaNaruto.unity`) mà vẫn giữ **100% PASS** toàn bộ quy trình kiểm thử tự động (`BuildAndTest.ps1 -CombatQA`).

## 1. Hiệu năng thực tế trên Intel UHD (1920 × 1080)

Đo trực tiếp bằng `-vsbench` trên cùng cấu hình **Intel Core i5-1235U + Intel UHD Graphics** ([Benchmark_V9.json](Benchmark_V9.json)):

| Chỉ số | Trước nâng cấp | Sau nâng cấp V9 | Cải thiện |
| --- | ---: | ---: | ---: |
| **Thấp — FPS trung bình** | 28,42 FPS | **36,44 FPS** | **+28,2%** |
| **Thấp — 1% Low FPS** | 18,32 FPS | **22,75 FPS** | **+24,2%** |
| **Thấp — CPU / GPU ms** | 35,23 / 27,50 ms | **27,45 / 21,33 ms** | **-7,8 / -6,2 ms** |
| **Trung bình — FPS trung bình** | 18,38 FPS | **23,23 FPS** | **+26,4%** |
| **Trung bình — 1% Low FPS** | 12,70 FPS | **15,70 FPS** | **+23,6%** |
| **Trung bình — Tam giác/khung hình** | 2.087.811 | **1.534.090** | **-26,5% (-553k tris)** |

Các tối ưu kỹ thuật đã triển khai:
- Khôi phục tương thích **URP SRP Batcher** (thống nhất `UnityPerMaterial` CBUFFER cho `ForwardLit`, `ShadowCaster`, `DepthOnly` trên `NarutoAnimeTriplanarCel`, `VillagePalette`, `GardenWind`).
- Bật **Static Batching** cho toàn bộ 316 ô `VillageStreets` và chia 5 mesh nguyên khối lớn của Làng Lá thành **26 ô spatial culling** (giữ nguyên 100% `MeshCollider` gốc).
- Tách cây/hoa/biểu ngữ 5 làng ngoài vào hệ thống distance streaming của `ShinobiWorldRegionManager`, tối ưu lưới `GardenMesh` (~55% tam giác gọn hơn, giữ nguyên tán vẽ anime), ẩn renderer nội thất khi ở ngoài trời và giảm tần suất quét render 337 cửa.

## 2. Phân hóa mặt đường 6 làng & Cư dân V9

- Mỗi làng có vật liệu mặt đường, mạch vữa và sắc độ kiến trúc riêng qua shader toàn cục (`_VillageRoadTint`, `_VillageRoadCrevice`, `_VillageWallTint`): Làng Lá (đá vôi ấm), Làng Cát (đá sa thạch vàng + cát mịn), Làng Sương Mù (đá xanh rêu ẩm), Làng Mưa (đá bazan ướt phản chiếu bầu trời), Làng Đá (đá đỏ cao nguyên), Làng Mây (đá hoa cương sương giá + tuyết bay).
- Nâng cấp mô hình 6 nhóm cư dân trong Blender 5.2 (`build_village_life.py` → `VillageLife.fbx`) theo tỉ lệ anime hài hòa hơn với Naruto V2 và mượt hóa dáng đi trong `VillageWalker.cs`.

| Làng Cát (Suna) | Làng Sương Mù (Kiri) | Làng Mưa (Ame) |
| --- | --- | --- |
| ![Suna](Medium_Suna.png) | ![Kiri](Medium_Kiri.png) | ![Ame](Medium_Ame.png) |

| Làng Lá (Konoha) | Làng Đá (Iwa) | Làng Mây (Kumo) |
| --- | --- | --- |
| ![Konoha](Medium_Konoha.png) | ![Iwa](Medium_Iwa.png) | ![Kumo](Medium_Kumo.png) |

## 3. Âm thanh môi trường 6 làng (Không nhạc nền)

- Khắc phục lỗi Làng Mưa dùng chung tiếng gió Làng Lá; tạo 6 bản âm thanh thiên nhiên riêng biệt (`AMB_Konoha`, `AMB_Suna`, `AMB_Kiri`, `AMB_Kumo`, `AMB_Iwa`, `AMB_Ame`) tự động chuyển mượt khi di chuyển giữa các làng và giảm âm tự nhiên khi bước vào trong nhà.
- Bổ sung 4 hiệu ứng âm thanh mới: `SFX_UpgradeForge`, `SFX_TrialGong`, `SFX_StampChime`, `SFX_CoinRyo`. Vẫn giữ đúng quy ước không có `MusicSource`/`BGM_*` và không phụ đề (`TODO_SUBTITLE`).

## 4. Thử Thách Lục Đại Nhẫn Thôn (`F7`) & Lò Rèn Nâng Cấp (`F8`)

- **Thử Thách 6 Làng (`F7` hoặc từ Bản đồ `M`):** 6 trận đối đầu thực sự với thủ lĩnh đại diện mỗi làng (*Kakashi, Gaara, Kisame, Killer Bee, Deidara, Pain*). Thắng lần đầu nhận **+300 Ryo**, hoàn thành đủ **6/6** nhận thêm **+800 Ryo** và danh hiệu **Hộ Vệ Nhẫn Giới**; có thể tái đấu (+75 Ryo).
- **Lò Rèn & Nâng Cấp Nhẫn Giả (`F8` hoặc phím `G` trước Cửa hàng Nhẫn cụ / Lò rèn):** dùng Ryo nâng cấp 4 nhánh chỉ số (tối đa cấp 5 mỗi nhánh): *Thể Chất Uzumaki (+180 HP/cấp)*, *Mạch Tiên Chakra (+35 CK/cấp)*, *Thể Thuật & Nhẫn Cụ (+15 Công/cấp)*, *Nhẫn Giáp Hộ Thân (+10 Thủ/cấp)* và mua nhanh Mì Ramen Ichiraku.
- Toàn bộ tiến trình thử thách và cấp nâng cấp được lưu trong `JourneySave` (phiên bản v3, tương thích ngược hoàn toàn với bản lưu v1 & v2).

| Thử Thách 6 Làng (`F7`) | Lò Rèn & Nâng Cấp (`F8`) |
| --- | --- |
| ![Trials](ui_17_trials_1080p.png) | ![Upgrades](ui_16_upgrades_1080p.png) |

| Menu Tạm Dừng | Bản Đồ Thế Giới (`M`) |
| --- | --- |
| ![Pause](ui_05_pause_menu_1080p.png) | ![WorldMap](ui_06_world_map_konoha_1080p.png) |

## 5. Kết quả kiểm thử tự động bản Windows

[Xem báo cáo UI QA 29/29 PASS](ui_qa_report.txt):
- Giao diện, lưu/tải, Lò Rèn, Thử Thách & 6 âm thanh môi trường: **29/29 PASS**
- Di chuyển 3C: **39/39 PASS** · Va chạm: **7/7 PASS** · Cửa & nội thất: **9/9 PASS** · 6 làng: **56/56 PASS**
- Kỹ năng & kết ấn: **0 lỗi** · 49 nhân vật phản công: **75/75 PASS** · Action & Duel: **270/270 khung hình**
