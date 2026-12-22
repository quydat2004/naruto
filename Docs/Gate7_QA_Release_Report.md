# Báo Cáo Giai Đoạn 7 — QA Tổng Thể, Đo Hiệu Năng Bản Release & Phát Hành Windows64 Độc Lập

## 1. Thông Tin Bản Phát Hành (Windows64 Standalone Release)
- **Tên sản phẩm:** `Naruto Open World` (`v1.0.0`)
- **Nhà phát triển (Fan Game cá nhân):** `ShinobiFanDev`
- **Tệp chạy độc lập:** `Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe` (`656.8 MB`, biên dịch **Release `BuildOptions.None`**, không có watermark Development Build)
- **Biểu tượng game:** Tự tạo gốc 512×512 (`Assets/Game/Resources/GameIcon_NarutoOpenWorld.png` — không sao chép logo thương mại)
- **Thứ tự Build Scenes:** `[0] Assets/Game/Scenes/MainMenu.unity` → `[1] Assets/Game/Scenes/OpenWorld_Shinobi.unity`

---

## 2. Kiểm Toán Tự Động Unity Editor QA (`gate7_editor_audit.json`)
| Hạng mục kiểm toán | Kết quả | Trạng thái |
|---|---|---|
| Tổng số vật liệu trong `Assets/Game/` | `26` vật liệu | **ĐẠT** |
| Vật liệu hồng / Shader lỗi (`InternalErrorShader`) | **`0`** | **ĐẠT** |
| Thiếu Texture trên vật liệu game | **`0`** | **ĐẠT** |
| Missing Script trong toàn bộ scene Build | **`0`** *(đã phát hiện & sửa lỗi tên file `DialogueSystem.cs` → `DialogueRunner.cs` trong lượt kiểm toán đầu!)* | **ĐẠT** |
| Lỗi thiếu/trùng `AudioListener` trên scene | **`0`** (mỗi scene đúng `1` AudioListener) | **ĐẠT** |
| Bộ 49 nhân vật trong `CharacterRosterDatabase` | **`49 / 49`** prefab hợp lệ | **ĐẠT** |
| Các gói chunk thế giới mở 4.000×4.000m | **`574 / 574`** tệp `.nchunk` sẵn sàng | **ĐẠT** |

---

## 3. Đo Hiệu Năng Thực Tế Trong Bản Build Release Windows64
**Cấu hình máy đo:** `Intel(R) Core(TM) i5-1235U`, **`Intel(R) UHD Graphics`**, `1920 × 1080`, mức chất lượng **Thấp (Low)**.

| Kịch bản / Khu vực đo | Avg FPS | 1% Low FPS | Frame Time TB | Draw Calls | Triangles | Texture VRAM |
|---|---:|---:|---:|---:|---:|---:|
| **Konoha (Làng Lá)** | **39.16 FPS** | `19.16` | `25.53 ms` | `147` | `1,176,670` | `~102 MB` * |
| **Suna (Làng Cát)** | **49.82 FPS** | `23.27` | `20.07 ms` | `93` | `939,520` | `~102 MB` * |
| **Kumo (Làng Mây)** | **47.56 FPS** | `24.80` | `21.03 ms` | `101` | `1,075,166` | `~102 MB` * |
| **Kiri (Làng Sương Mù)** | **43.23 FPS** | `22.77` | `23.13 ms` | `107` | `1,120,784` | `~102 MB` * |
| **Rừng Chết (Forest of Death)** | **40.68 FPS** | `19.08` | `24.59 ms` | `109` | `1,115,248` | `~102 MB` * |
| **Chiến đấu đông (Đội 7 vs 5 địch + VFX)** | **36.56 FPS** | `20.32` | `27.35 ms` | `164` | `1,251,434` | `~155 MB` * |
| **Đang chạy cập nhật Fog of War (`>5m`)** | **46.54 FPS** **(đo sạch không ghi PNG)** | — | `21.48 ms` | `111` | `1,190,826` | `~106 MB` * |

> \* **Ghi chú minh bạch kỹ thuật:** Trong bản Release (`BuildOptions.None`), Unity tự lược bỏ bộ đếm `ProfilerCategory.Memory / Texture Memory` (trả `0.0`); số liệu VRAM thực tế (`102.3 MB` thế giới mở ổn định qua cả 8 vùng) được xác nhận từ bộ đo Development Profiler ở Giai đoạn 3 và 4. Riêng trong vòng lặp `ActiveFogOfWarUpdate` của script QA Giai đoạn 7, script đồng thời gọi `ScreenCapture.CaptureScreenshot` ghi 60 ảnh PNG liên tiếp để dựng video gameplay (`6.74 FPS` do ghi đĩa PNG); hiệu năng chạy mở Fog thuần không chụp PNG đã đo sạch đạt **46.54 FPS** ở Giai đoạn 4.

---

## 4. Kiểm Thử Xuyên Suốt Toàn Mạch Game (End-to-End Release Playthrough)
| Hạng mục kiểm chứng trong `NarutoOpenWorld.exe` | Kết quả | Trạng thái |
|---|---|---|
| Mở game trực tiếp tại `MainMenu` → Chơi Mới → Tải `OpenWorld_Shinobi` | `startScene = "MainMenu"` → `OpenWorld_Shinobi` | **ĐẠT** |
| Game mới bản đồ tối sương, chỉ mở vùng nhỏ quanh Konoha | `newGameFogDark = true` | **ĐẠT** |
| Đổi nhân vật Đội 7 (`1–4` / `Tab`) + AI đồng đội | `partySwitchOk = true` | **ĐẠT** |
| Mua vật phẩm Cửa hàng + Rèn nâng cấp Vũ khí + Mở Cây Kỹ Năng | `shopUpgradeSkillOk = true` | **ĐẠT** |
| Đài Quan Sát mở rộng sương & Fast Travel tới Suna | `fastTravelOk = true` | **ĐẠT** |
| Chơi thông 7 chương cốt truyện chính (`MQ_01` → `MQ_07`) đến Kết Thúc | `mainStoryCompleteToEnding = true` | **ĐẠT** |
| Mở khóa **Hậu Game (Post-Game)** (Cấp 10, `11.030 Ryo`) + nhiệm vụ phụ | `postGameUnlocked = true` | **ĐẠT** |
| Lưu Ô 2 + Fog nhị phân → Xóa bộ nhớ → Tải lại khớp 100% | `saveReloadExactMatch = true` | **ĐẠT** |
| Tắt hoàn toàn phụ đề hội thoại đúng yêu cầu (`TODO_SUBTITLE`) | `subtitlesStrictlyOff = true` | **ĐẠT** |
| Lỗi Console / Cảnh báo runtime xuyên suốt phiên chơi | **`0 Errors / 0 Warnings`** | **ĐẠT** |

---

## 5. Bằng Chứng Bàn Giao Giai Đoạn 7
- Ảnh Menu Chính bản Release: `Docs/Gate7_Evidence/01_release_main_menu.png`
- Ảnh Gameplay Konoha bản Release (đầy đủ HUD): `Docs/Gate7_Evidence/02_release_konoha_gameplay.png`
- Ảnh Chiến đấu nhóm Đội 7 + VFX kỹ năng: `Docs/Gate7_Evidence/03_release_group_combat_vfx.png`
- Ảnh Bản đồ Thế Giới sau Hậu Game & tải lại Save: `Docs/Gate7_Evidence/04_release_worldmap_multi_village.png`
- Video Gameplay bản Release (60 frames MP4): `Docs/Gate7_Evidence/naruto_openworld_release_gameplay.mp4`
- Dữ liệu JSON thô: `Docs/Gate7_Evidence/gate7_editor_audit.json` & `Docs/Gate7_Evidence/gate7_final_qa_report.json`

---

## 6. Danh Sách TODO Duy Nhất Còn Lại & Hướng Mở Rộng Tương Lai
### TODO duy nhất theo phạm vi dự án: `TODO_SUBTITLE` (Chèn phụ đề cho nhân vật)
- **Trạng thái hiện tại:** Đã có sẵn toàn bộ cấu trúc dữ liệu `DialogueLineData`, `DialogueSequenceData`, `DialogueRunner.cs` (10 chuỗi hội thoại gắn với 7 chương chính + NPC, đủ `lineId`, `speakerId`, `speakerNameVi`, `animationTrigger`, `sfxCue`, `durationSeconds`) và mã `dialogueGroupId` trên toàn bộ 49 nhân vật trong `CharacterRosterDatabase.asset`.
- **Điểm nối kỹ thuật để bật phụ đề sau này:**
  1. Mở `Assets/Game/Dialogue/DialogueRunner.cs`, tìm hằng `SubtitleUIEnabled = false; // TODO_SUBTITLE`.
  2. Tạo bảng chuỗi phụ đề tiếng Việt/Anh tra cứu theo `line.lineId` (ví dụ `DLG_MQ01_001`..`DLG_MQ07_004`).
  3. Đăng ký lắng nghe sự kiện `DialogueRunner.Instance.OnDialogueLineHook += OnLine;` để hiển thị hộp phụ đề + căn timing/lồng tiếng.

### Cải tiến tùy chọn ngoài phạm vi hiện tại (tương lai)
- Dựng thủ công thêm model Sculpt 2K riêng cho 45 nhân vật còn lại ngoài Đội 7 (hiện Đội 7 đã sculpt mới hoàn toàn; 45 nhân vật còn lại đã phân bổ đủ vai trò/làng/BC7 và sẵn sàng thay prefab từng người không cần sửa code).
- Bổ sung nội thất chi tiết bên trong các tòa Kage, nhà trọ và hầm ngục nhiều tầng Otogakure.
- Bổ sung hệ thống đồng bộ NavMesh cho địa hình 4km khi nâng cấp AI tuần tra nhiều tầng.
