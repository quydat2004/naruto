# Báo Cáo Giai Đoạn 5 — Lối Chơi Cốt Lõi, Chiến Đấu, Boss AI, NPC & Mạch Truyện Chính 7 Chương

## 1. Tóm Tắt Các Hệ Thống Lối Chơi Hoàn Thiện
- **Điều khiển 3C Nhẫn Giả (`NinjaPlayerController.cs`) & Camera Né Tường (`NinjaThirdPersonCamera.cs`):**
  - Đầy đủ đi/chạy nhanh/nhảy 2 bước/né dash có khung bất tử (i-frame)/đỡ & phản đòn (parry).
  - **Leo tường/vách đá/cây bằng Chakra** (bám pháp tuyến bề mặt khi giữ chạy gặp tường và còn Chakra).
  - **Chạy trên mặt nước khi đủ Chakra**, tự động chuyển sang **Bơi (`Swim`)** khi hết Chakra.
  - Camera góc nhìn thứ ba mượt, dùng `SphereCast` chống xuyên tường/địa hình, khóa mục tiêu nhẹ (`Q`) và hỗ trợ tắt rung màn hình cho người nhạy cảm.
- **Chiến Đấu & Phản Ứng Nguyên Tố (`CombatController.cs` + `ElementalReactionSystem`):**
  - Combo 3 đòn (`LMB`), đòn nặng phá giáp (`K`), ném Kunai (`R`), kỹ năng đặc trưng (`E`: Rasengan, Chidori, Anh Hoa Xung Kích, Raikiri), chiêu cuối (`X`/`V`: Ảnh Phân Thân, Thiên Điểu Lưu, Hồi Phục Chưởng Tiên, Kamui).
  - 4 phản ứng nguyên tố: *Hỏa Phong Bộc Phá* (`+45%`), *Lôi Thủy Cảm Điện* (`+40%` + choáng), *Dung Nham Phá Giáp* (`+35%`), *Bão Lôi Trảm* (`+35%`).
- **Kẻ Địch & Boss Đa Giai Đoạn (`EnemyAIController.cs`):**
  - Máy trạng thái tuần tra → phát hiện → truy đuổi → tấn công / tung chiêu Boss → choáng → hạ gục; Boss kích hoạt trạng thái phẫn nộ Giai đoạn 2 dưới 50% HP. Hỗ trợ chỉnh độ khó Dễ/Thường/Khó.
- **NPC Làng Sinh Hoạt (`VillageNPCController.cs`) & Hệ Thống Hội Thoại Tắt Phụ Đề (`DialogueRunner.cs` — `TODO_SUBTITLE`):**
  - 10 NPC tiêu biểu tại các làng (Tsunade, Iruka, Jiraiya, Konohamaru, Hinata, Gaara, Onoki, A, Mei, Konan) đi tuần ban ngày, trú khi mưa/đêm và tránh giao tranh khi có chiến đấu gần đó.
  - Cấu trúc dữ liệu hội thoại đầy đủ `lineId`, `speakerId`, `speakerNameVi`, `animationTrigger`, `sfxCue` cho toàn bộ 7 chương truyện & NPC, nhưng **tắt hoàn toàn giao diện phụ đề (`SubtitleUIEnabled = false; // TODO_SUBTITLE`)** đúng yêu cầu dự án.
- **Mạch Nhiệm Vụ Chính 7 Chương (Khởi Đầu → Kết Thúc → Hậu Game) & 5 Hoạt Động Phụ (`QuestAndStoryManager.cs`):**
  - `MQ_01` Konoha/Rừng Chết → `MQ_02` Suna (Boss Deidara, mở khóa Gaara) → `MQ_03` Kiri (Boss Kisame) → `MQ_04` Kumo/Thiết Quốc (Boss Obito, mở khóa Itachi) → `MQ_05` Ame (Boss Pain) → `MQ_06` Thung Lũng Tận Cùng (Boss Madara) → `MQ_07` Kết Thúc tại Konoha + Cutscene không phụ đề + **Mở khóa Hậu Game**.
  - 5 hoạt động phụ: Truy nã Boss Sasori, Thu thập 5 Cuộn Thư cổ, Giải đố Tam Ấn Uzushio, Thử thách leo vách 7 Hokage, Võ Đài Chūnin Konoha.

---

## 2. Kết Quả Kiểm Chứng Bản Build Windows64 Độc Lập
**Môi trường:** `Builds/Gate5_GameplayVerify_Dev/Naruto_Gate5_Verify.exe` (`-gate5verify`), Intel(R) UHD Graphics, `1920×1080`.

| Hạng mục kiểm chứng | Kết quả thực tế | Trạng thái |
|---|---|---|
| Số NPC làng hoạt động | `10` NPC (Kage, thương nhân, sư phụ, dân làng) | **ĐẠT** |
| Cấu trúc hội thoại có sẵn & tắt phụ đề (`TODO_SUBTITLE`) | `10` chuỗi hội thoại, `subtitlesStrictlyDisabled = true` | **ĐẠT** |
| Chiến đấu trực tiếp Đội 7 | Gây sát thương, VFX chiêu thức, đổi nhân vật mượt | **ĐẠT** |
| Chạy thông mạch nhiệm vụ chính | **7 / 7 chương hoàn thành** (`MQ_01 → MQ_07`) | **ĐẠT** |
| Hoạt động phụ (Truy nã/Cuộn thư/Giải đố/Leo/Võ đài) | **5 / 5 hoàn thành** | **ĐẠT** |
| Mở khóa Kết thúc & Chế độ Hậu Game | `mainStoryFinished = true`, `postGameUnlocked = true` | **ĐẠT** |
| Lỗi Console / Cảnh báo runtime | **0 Errors / 0 Warnings** | **ĐẠT** |

---

## 3. Ảnh Bằng Chứng Chụp Từ Build Windows64
- Đội 7 chiến đấu & NPC Konoha (Tsunade, Iruka): `Docs/Gate5_Evidence/01_combat_team7_elemental_reaction.png`
- Đột kích Làng Mưa Amegakure (Mưa & Fast Travel): `Docs/Gate5_Evidence/02_boss_pain_ame_rain.png`
- Cao trào Thung Lũng Tận Cùng đối đầu Boss Madara: `Docs/Gate5_Evidence/03_boss_madara_valley_climax.png`
- Kết thúc mạch truyện chính tại Konoha & mở Hậu Game (không phụ đề): `Docs/Gate5_Evidence/04_ending_victory_postgame.png`
