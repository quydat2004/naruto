# Báo Cáo Giai Đoạn 3 — Thế Giới Mở 4.000 × 4.000 m, 13 Làng, Streaming Chunk 250 m & Thời Tiết

## 1. Tóm Tắt Kiến Trúc Hoàn Thiện
- **Hệ trục Unity chuẩn hóa (`+Z` = Bắc, `+X` = Đông, `+Y` = Cao, Konoha trung tâm `(0, 0, 0)`):** Đã xác minh toán học trực tiếp và lập bảng tọa độ toàn bộ 15 vùng / 22 nút giao thông trong [Gate3_World_Coordinate_Table.md](Gate3_World_Coordinate_Table.md).
- **Streaming Chunk 250 × 250 m (KHÔNG import nguyên khối 14.2M tris):**
  - Bake **574 chunk nhị phân nén (`StreamingAssets/WorldChunks/*.nchunk`)** từ toàn bộ 13 làng (`LOD0` + `LOD1`), 257 ô địa hình 250 m, 221 ô thực vật `LOD1`, 54 đoạn đường liên thông, 3 lớp nước và 13 địa danh POI (`ValleyOfTheEnd`, `ForestOfDeath`, `SouthGate`, `HeroesCemetery`, `TrainingGrounds`, `OtoLab`, `TakiPass`, `Myoboku`, `RyuchiCave`, v.v.).
  - `WorldChunkStreamer.cs` tự động nạp/hủy theo khoảng cách quanh nhân vật (giải phóng mesh ngay khi ra khỏi tầm), ghép gọn mỗi làng còn **1–2 Draw Call** dùng shader cel-shaded `Naruto/WorldCel` + GPU Instancing + đổ bóng một mặt (`Cull Back`).
  - Nạp toàn bộ **1.159 BoxCollider** đơn giản hóa công trình làng từ `colliders_unity.json` + `MeshCollider` cho mặt đường/cầu/địa hình (`surface`), gắn 15 cột mốc **Fast Travel Shrine** phát sáng.
- **Khí hậu & Chu kỳ Ngày/Đêm (`WeatherAndDayNightManager.cs`):**
  - Chu kỳ ngày/đêm 24h liên tục (Sáng / Trưa / Hoàng hôn / Đêm) đồng bộ hướng nắng, màu trời, sương xa tuyến tính và ánh sáng môi trường 3 vùng (Trilight).
  - 14 vùng thời tiết đặc trưng: Mưa `Amegakure`, Sương mù `Kirigakure`, Bão cát `Sunagakure`, Tuyết rơi `Thiết Quốc`, Biển mây `Kumogakure`, Hơi suối nóng `Yugakure`, Hơi thác `Thung Lũng Tận Cùng`, Nắng ấm `Konoha`.
  - Shader nước anime stylized `Naruto/WaterStylized` có sóng nhấp nhô, bọt nước và phản chiếu Fresnel nhẹ cho Intel UHD.

---

## 2. Kết Quả Đo Hiệu Năng & Kiểm Chứng Bản Build Windows64 Độc Lập
**Môi trường:** `Builds/Gate3_OpenWorldVerify_Dev/Naruto_Gate3_Verify.exe` (`-gate3verify`), Intel(R) UHD Graphics, `1920×1080`, mức chất lượng **Thấp (Low)**.

### 2.1 Hiệu năng từng làng / vùng lớn
| Vùng / Làng | Cao độ mặt đất (Y) | Thời tiết kích hoạt | Số chunk đang nạp | Avg FPS | 1% Low | Draw Calls | Triangles | Texture VRAM |
|---|---:|---|---:|---:|---:|---:|---:|---:|
| **Konoha (Làng Lá)** | `1.75 m` | Nắng ấm | `88` | **56.55 FPS** | `23.41` | `58` | `1,059,507` | `102.3 MB` |
| **Suna (Làng Cát)** | `24.03 m` | Bão cát Sunagakure | `46` | **47.06 FPS** | `23.29` | `37` | `848,224` | `102.3 MB` |
| **Iwa (Làng Đá)** | `149.01 m` | Cao nguyên khô | `66` | **46.85 FPS** | `20.13` | `52` | `829,347` | `102.3 MB` |
| **Kumo (Làng Mây)** | `235.01 m` | Biển mây Kumogakure | `63` | **51.72 FPS** | `22.42` | `46` | `992,642` | `102.3 MB` |
| **Kiri (Làng Sương Mù)** | `-6.00 m` | Sương mù Kirigakure | `55` | **50.85 FPS** | `26.70` | `38` | `1,023,474` | `102.3 MB` |
| **Ame (Làng Mưa)** | `19.01 m` | Mưa Amegakure | `83` | **50.71 FPS** | `23.38` | `69` | `1,087,747` | `102.3 MB` |
| **Iron (Thiết Quốc)** | `166.01 m` | Tuyết Thiết Quốc | `61` | **56.13 FPS** | `20.98` | `39` | `537,483` | `102.3 MB` |
| **Thung Lũng Tận Cùng** | `48.01 m` | Hơi thác nước (Hoàng hôn) | `89` | **41.67 FPS** | `18.86` | `63` | `1,412,090` | `102.3 MB` |

> **Nhận xét:** Mọi làng lớn đều đạt **41.7 – 56.6 FPS** trên Intel UHD 1080p (vượt xa chuẩn 30 FPS), Draw Calls rất gọn (`37 – 69`), Texture VRAM ổn định đúng `102.3 MB` không tăng dần khi di chuyển xuyên 4 km!

### 2.2 Kiểm chứng tuyến đường liên thông (Đi bộ xuyên bản đồ không rơi map)
| Tuyến kiểm chứng | Tổng quãng đường | Số điểm kiểm tra | Số điểm chạm mặt đất Collider | Tỷ lệ liền mạch | Trạng thái |
|---|---:|---:|---:|---:|---|
| **Konoha → Suna** (`Cross→West→Ford→Ame→Suna`) | `2,549.8 m` | `69` | `69` | **100.0%** | **ĐẠT** |
| **Konoha → Kumo** (`Cross→East→Pass→Valley→Yu→Kumo`) | `2,750.3 m` | `75` | `75` | **100.0%** | **ĐẠT** |
| **Konoha → Kiri** (`Cross→East→Waves→Dock→Kiri`) | `2,146.0 m` | `59` | `59` | **100.0%** | **ĐẠT** |

- **Console Errors / Warnings:** **`0 Errors / 0 Warnings`**.

---

## 3. Ảnh Bằng Chứng Chụp Từ Bản Build Windows64
- Làng Lá (Konoha, trưa nắng): `Docs/Gate3_Evidence/01_konoha_day.png`
- Làng Cát (Suna, bão cát): `Docs/Gate3_Evidence/02_suna_sand.png`
- Làng Đá (Iwa, cao nguyên cầu treo): `Docs/Gate3_Evidence/03_iwa_plateau.png`
- Làng Mây (Kumo, đỉnh cột đá): `Docs/Gate3_Evidence/04_kumo_clouds.png`
- Làng Sương Mù (Kiri, quần đảo & nước stylized): `Docs/Gate3_Evidence/05_kiri_fog.png`
- Làng Mưa (Ame, tháp công nghiệp mưa rơi): `Docs/Gate3_Evidence/06_ame_rain.png`
- Thiết Quốc (Iron, thành samurai tuyết rơi): `Docs/Gate3_Evidence/07_iron_snow.png`
- Thung Lũng Tận Cùng (Hoàng hôn): `Docs/Gate3_Evidence/08_valley_sunset.png`
