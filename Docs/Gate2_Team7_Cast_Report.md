# Báo Cáo Giai Đoạn 2 — Đội 7 Chuẩn Anime, Danh Mục 49 Nhân Vật & Hệ Thống Đội Hình AI

## 1. Tóm Tắt Hoàn Thành
- Đã hoàn thiện 3 nhân vật còn lại của **Đội 7 cuối Shippuden** theo cùng quy trình sculpt base mesh anime thủ công + mắt hốc sâu parallax + smoothed outline normals + 65 xương Humanoid (đủ 30 xương ngón tay) + 18 animation clips + `Naruto/AnimeCel` SDF shader + 3 cấp LOD (`LOD0/LOD1/LOD2`):
  - **Uchiha Sasuke (168 cm)**: Mắt Sharingan đỏ 3 phẩy, tóc mái ôm má + chỏm sau Uchiha, áo choàng đen biểu tượng quạt Uchiha, thắt lưng dây tím, kiếm Kusanagi, VFX **Thiên Điểu (Chidori)** & **Thiên Điểu Lưu**.
  - **Haruno Sakura (161 cm)**: Mắt ngọc lục bảo, ấn Bách Hào (Byakugo) trán, băng trán đỏ, tóc bob hồng nhiều lớp, áo qipao đỏ không tay, váy hồng, bốt tím, VFX **Anh Hoa Xung Kích** & **Chưởng Tiên Thuật Hồi Phục**.
  - **Hatake Kakashi (181 cm)**: Tóc bạc dựng nghiêng, băng trán nghiêng che mắt trái, mặt nạ che nửa mặt, áo giáp Jonin xanh ô-liu, găng bọc thép, VFX **Lôi Thiết (Raikiri)** & **Thần Uy (Kamui giới hạn)**.
- Đã nâng cấp **Uzumaki Naruto (166 cm)** đồng bộ `HeroSignatureVFX` & `PartyMemberAI`.
- Đã xây dựng hoàn chỉnh **Danh mục 49 nhân vật (`CharacterRosterDatabase.asset`)** phân chia rõ 4 đợt (Đội 7; Konoha 11 & thầy cô; Sannin/Hokage/Ngũ Đại Kage/làng khác; Akatsuki/phản diện/thế hệ mới), phân loại đầy đủ vai trò (`PlayableHero`, `PlayableCore`, `PartyAlly`, `QuestNPC`, `Boss`, `TownNPC`), phân bổ đúng 13 vùng làng và gắn sẵn mã hội thoại `dialogueGroupId` (`TODO_SUBTITLE`).
- Đã xây dựng hệ thống **Đội hình tối đa 4 người (`PartyManager.cs`)** đổi nhân vật tức thì bằng phím `1–4` / `Tab` và **AI đồng đội (`PartyMemberAI.cs`)** đi theo đội hình chữ V, bám địa hình, né vật cản/chống kẹt (>26m tự hồi vị trí), hỗ trợ chiến đấu cân bằng (~55% DPS) và **AI Trị liệu tự động** (Sakura tự động hồi máu cả đội khi đồng đội dưới 65% HP).

---

## 2. Kết Quả Kiểm Chứng Bản Build Windows64 Độc Lập
**Môi trường đo:** `Builds/Gate2_Team7Verify_Dev/Naruto_Gate2_Verify.exe` (`-gate2verify`), Intel(R) UHD Graphics, `1920×1080` Windowed, scene `Gate2_Team7Showcase.unity` (4 nhân vật Đội 7 + đường phố Konoha).

### 2.1 Thông số kỹ thuật Đội 7 (100% kiểm chứng trong build)
| Nhân vật | Chiều cao chuẩn Blender | Bounding Height (gồm chỏm tóc) | LOD0 Tris | Materials | Animation Clips | VFX Đặc Trưng |
|---|---:|---:|---:|---:|---:|---|
| Uzumaki Naruto | `1.66 m` | `1.741 m` | `24,388` | `3` | `18` | Rasengan, Ảnh Phân Thân, Kunai |
| Uchiha Sasuke | `1.68 m` | `1.790 m` | `14,872` | `3` | `18` | Chidori (tia sét), Thiên Điểu Lưu |
| Haruno Sakura | `1.61 m` | `1.692 m` | `14,968` | `3` | `18` | Anh Hoa Xung Kích, Hồi Phục Chưởng Tiên |
| Hatake Kakashi | `1.81 m` | `1.897 m` | `15,816` | `3` | `18` | Raikiri, Xoáy Kamui |

### 2.2 Hiệu năng & Kiểm thử tự động trong build Windows64
| Hạng mục kiểm chứng | Kết quả đo thực tế | Trạng thái |
|---|---|---|
| Mức **Thấp** (Low, 1080p) | **50.24 FPS** (1% Low: `25.25 FPS`), `69` DrawCalls, `574,844` Tris, `201.0 MB` Texture VRAM | **ĐẠT** (>30 FPS mục tiêu Intel UHD) |
| Mức **Trung bình** (Medium, MSAA 2x, 1080p) | **34.04 FPS** (1% Low: `24.00 FPS`), `73` DrawCalls, `738,345` Tris, `329.6 MB` VRAM | **ĐẠT** |
| Đăng ký toàn bộ cast | **49 / 49** nhân vật (0 thiếu prefab) | **ĐẠT** |
| Đổi đội hình `1–4` (`PartyManager`) | Chuyển mượt `0 → 1 → 2 → 3 → 0` giữ nguyên HP/Chakra | **ĐẠT (`true`)** |
| AI Đồng đội đi theo (`PartyMemberAI`) | 3 đồng đội tự bám đội hình chữ V theo Naruto >1.5m không kẹt | **ĐẠT (`true`)** |
| AI Hồi máu tự động (Sakura) | Tự phát hiện Naruto <65% HP, tung Chưởng Tiên Thuật & hồi `+240 HP` toàn đội | **ĐẠT (`true`)** |
| Lỗi Console / Cảnh báo runtime | **0 Errors / 0 Warnings** | **ĐẠT** |

---

## 3. Phân Loại 49 Nhân Vật Theo 4 Đợt
- **Đợt 1 (4 nhân vật — `PlayableHero`, Rig Sculpt chuẩn Anime mới):** `Naruto`, `Sasuke`, `Sakura`, `Kakashi`.
- **Đợt 2 (15 nhân vật — Konoha 11 & Thầy Cô):**
  - `PlayableCore` (4): `Hinata`, `Shikamaru`, `RockLee`, `Neji`.
  - `PartyAlly` (6): `Choji`, `Ino`, `Kiba`, `Shino`, `Tenten`, `Sai`.
  - `QuestNPC` (5): `Iruka`, `Asuma`, `Kurenai`, `MightGuy`, `Yamato`.
- **Đợt 3 (14 nhân vật — Sannin, Hokage & Ngũ Đại Kage):**
  - `PlayableCore` (1): `Gaara` (Suna).
  - `PartyAlly` (2): `Temari` (Suna), `KillerBee` (Kumo).
  - `QuestNPC` (11): `Tsunade`, `Jiraiya`, `Hiruzen`, `Minato`, `Kushina`, `Hashirama`, `Tobirama`, `Kankuro`, `Onoki` (Iwa), `A` (Kumo), `Mei` (Kiri).
- **Đợt 4 (16 nhân vật — Akatsuki, Phản Diện & Thế Hệ Mới):**
  - `PlayableCore` (1): `Itachi`.
  - `Boss` (11): `Orochimaru` (Oto), `Kabuto` (Oto), `Kisame` (Kiri), `Deidara` (Suna), `Sasori` (Suna), `Hidan` (Yu), `Kakuzu` (Taki), `Pain` (Ame), `Konan` (Ame), `Obito` (Iron), `Madara` (Valley).
  - `QuestNPC` / `TownNPC` (4): `Konohamaru`, `Boruto`, `Sarada`, `Mitsuki`.

---

## 4. Ảnh Bằng Chứng Chụp Từ Build Windows64
- Đội hình Đội 7 đối chiếu chiều cao (Low): `Docs/Gate2_Evidence/01_team7_lineup_low.png`
- Đội hình Đội 7 (Medium MSAA 2x): `Docs/Gate2_Evidence/02_team7_lineup_medium.png`
- Cận mặt Sasuke (Sharingan): `Docs/Gate2_Evidence/03_sasuke_closeup.png`
- Cận mặt Sakura (Byakugo & mắt ngọc): `Docs/Gate2_Evidence/04_sakura_closeup.png`
- Cận mặt Kakashi (băng trán nghiêng & mặt nạ): `Docs/Gate2_Evidence/05_kakashi_closeup.png`
- Kỹ năng đặc trưng Đội 7 (Raikiri, Anh Hoa Xung Kích, Chidori, Rasengan): `Docs/Gate2_Evidence/06_team7_signature_vfx.png`
- Kỹ năng thứ hai (Hồi phục Chưởng Tiên & Xoáy Kamui): `Docs/Gate2_Evidence/07_sakura_heal_kakashi_kamui.png`
- Kiểm thử AI đội hình di chuyển & hồi máu tự động: `Docs/Gate2_Evidence/08_party_ai_follow_and_heal.png`
