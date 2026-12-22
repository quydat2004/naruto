# Báo Cáo Giai Đoạn 4 — Bản Đồ Khám Phá Fog of War 2048×2048, Minimap/La Bàn & Fast Travel

## 1. Tóm Tắt Hệ Thống Đã Hoàn Thiện
- **Fog Texture `2048 × 2048` (`R8`, ~1.95 m/pixel trên thế giới 4.000×4.000m) — `FogOfWarSystem.cs`:**
  - Khi tạo game mới, **toàn bộ bản đồ phủ sương tối**, chỉ mở duy nhất vùng tròn nhỏ (~140 m) quanh điểm xuất phát Konoha.
  - Khi di chuyển vượt quá **5 m**, hệ thống tự đóng dấu cọ tròn mềm (smoothstep 0.55 → 1.0, bán kính 105 m) — **không mở ô vuông theo chunk**, không tụt FPS.
  - **15 Đài Quan Sát (Observation Viewpoints)** tại các điểm cao từng vùng mở quét rộng ~380 m kèm thông báo khám phá vùng mới và kích hoạt điểm Dịch Chuyển Nhanh.
  - Lưu/tải bằng **tệp nhị phân có phiên bản (`NFOG v1`, nén Deflate + bản sao lưu `.bak`)** tại `Application.persistentDataPath/Saves/fog_slotN.bin` — **tuyệt đối không dùng `PlayerPrefs`**.
- **Giao Diện Bản Đồ & Điều Hướng (`WorldMapAndMinimapUI.cs` + `Naruto/FogOfWarMapUI.shader`):**
  - **Minimap tròn góc trên trái** hiển thị trực tiếp địa hình qua lớp sương mù thời gian thực + mũi tên hướng nhân vật + **La bàn phía trên** có khoảng cách tới mục tiêu nhiệm vụ.
  - **Bản đồ thế giới toàn màn hình (phím `M`):** cuộn chuột zoom `1x–6x`, kéo chuột di chuyển, bảng thống kê **% khám phá từng vùng trong 15 vùng** và tổng % Nhẫn Giới.
  - **Quy tắc ẩn biểu tượng nghiêm ngặt:** Mọi biểu tượng làng/Fast Travel/cửa hàng **bị ẩn hoàn toàn** khi chưa khám phá (trừ dấu chỉ đường nhiệm vụ đang hoạt động). Chỉ cho phép **Fast Travel** tới các đền mốc đã kích hoạt.

---

## 2. Kết Quả Kiểm Chứng Bản Build Windows64 Độc Lập
**Môi trường:** `Builds/Gate4_FogVerify_Dev/Naruto_Gate4_Verify.exe` (`-gate4verify`), Intel(R) UHD Graphics, `1920×1080`, mức Thấp (Low).

| Tiêu chí kiểm chứng | Kết quả đo thực tế | Trạng thái |
|---|---|---|
| Độ phân giải Fog Texture | `2048 × 2048` (`R8`) | **ĐẠT** |
| Trạng thái Game Mới (New Game) | Tối gần hết (`0.17%`), chỉ hiện `1` biểu tượng (`Konoha`), Suna/Kiri/Kumo ẩn hoàn toàn | **ĐẠT (`true`)** |
| Chặn Fast Travel điểm chưa mở | `TryFastTravel("Suna")` trả về `false` kèm cảnh báo rõ | **ĐẠT (`true`)** |
| Hiệu năng đứng yên vs Đang chạy mở Fog (`>5m/lần`) | Idle: **51.77 FPS** • Đang chạy mở 23 dấu Fog: **46.54 FPS** (không giật/tụt dưới 30 FPS) | **ĐẠT** |
| Đài Quan Sát & Mở khóa Fast Travel | Quét Suna lên **87.0%**, hiện banner khám phá, mở `★ Suna`, Kiri vẫn ẩn, dịch chuyển tới Suna thành công | **ĐẠT (`true`)** |
| Lưu nhị phân → Xóa trắng → Tải lại | Lưu `fog_verify_slot1.bin` (`48.9 KB`), reset về `0.17%`, tải lại khớp tuyệt đối **2.46%** & giữ nguyên `★ Suna` | **ĐẠT (`true`)** |
| Lỗi Console / Cảnh báo runtime | **0 Errors / 0 Warnings** | **ĐẠT** |

---

## 3. Ảnh Bằng Chứng Chụp Từ Build Windows64
- HUD Minimap tròn + La bàn đầu game: `Docs/Gate4_Evidence/01_newgame_minimap_hud.png`
- Bản đồ Thế giới Game Mới (tối sương, chỉ hiện Konoha): `Docs/Gate4_Evidence/02_newgame_worldmap_dark.png`
- Banner thông báo Đài Quan Sát Làng Cát: `Docs/Gate4_Evidence/03_viewpoint_discovery_banner.png`
- Bản đồ Thế giới sau khám phá (mép sương tan mềm, Konoha 15%, Suna 87%, vùng khác ẩn `???`): `Docs/Gate4_Evidence/04_worldmap_after_explore.png`
- Bản đồ Thế giới sau khi Lưu nhị phân → Reset → Tải lại (khớp 100%): `Docs/Gate4_Evidence/05_worldmap_after_reload.png`
