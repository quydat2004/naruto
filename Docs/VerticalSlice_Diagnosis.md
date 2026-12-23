# Báo Cáo Chẩn Đoán Trực Quan Hiện Trạng (Đối Chiếu Thẳng Thắn Với Chuẩn Anime Game Cao Cấp)

> **Mục đích:** Đánh giá trung thực 100% chất lượng hình ảnh, chuyển động và nguồn gốc asset của bản build Windows64 hiện tại (`Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe`) ở độ phân giải **1920×1080** — **không dùng FPS, draw calls hay checklist QA để che giấu lỗi thẩm mỹ**.  
> **Bằng chứng hiện trạng đã quay/chụp trực tiếp (không cắt ghép):**
> - Video hiện trạng không cắt ghép (Konoha → Chiến đấu Đội 7 → Rừng Chết → Làng Cát): [current_build_diagnosis_uncut.mp4](VerticalSlice_Diagnosis/current_build_diagnosis_uncut.mp4) *(98 frame, 1920×1080)*
> - Ảnh 1920×1080: [Cận mặt](VerticalSlice_Diagnosis/before_01_closeup_face_1080p.png) • [Toàn thân trước](VerticalSlice_Diagnosis/before_02_fullbody_front_1080p.png) • [Toàn thân nghiêng](VerticalSlice_Diagnosis/before_03_fullbody_side_1080p.png) • [Phố chính](VerticalSlice_Diagnosis/before_04_konoha_main_street_1080p.png) • [Toàn cảnh Konoha & Vách Hokage](VerticalSlice_Diagnosis/before_05_konoha_panorama_hokage_1080p.png) • [Chiến đấu Đội 7](VerticalSlice_Diagnosis/before_06_team7_signatures_1080p.png) • [Rừng Chết](VerticalSlice_Diagnosis/before_07_forest_of_death_1080p.png) • [Làng Cát Suna](VerticalSlice_Diagnosis/before_08_suna_village_1080p.png)

---

## 1. Bảng Đối Chiếu Thẳng Thắn Với Chuẩn Anime Game Cao Cấp (Genshin Impact / Naruto Storm)

| Tiêu chí thẩm mỹ | Hiện trạng nhìn thấy trên ảnh 1920×1080 | Chuẩn mục tiêu lát cắt mẫu | Mức độ nghiêm trọng |
|---|---|---|---|
| **Silhouette & Tỷ lệ Naruto** | Vai vuông tách rời như ống Lego màu đen, tay/chân dạng ống trụ đều, bàn tay dẹt thô cứng, dáng đứng chữ A cứng đờ (`before_01`, `before_02`, `before_03`) | Tỷ lệ anime 6.8–7 đầu thanh thoát, vai xuôi nối liền tay tự nhiên, cổ tay/mắt cá thon gọn, bàn tay có khối ngón tự nhiên | **NGHIÊM TRỌNG — BẮT BUỘC DỰNG LẠI** |
| **Mặt, Mắt & Tóc Naruto** | Tóc là hàng chục hình nón vàng đâm chéo nhau thô bạo xuyên qua băng trán; da mặt bẹt một màu; râu mèo là 6 nét thẳng đen; mắt thiếu bóng mi trên & chiều sâu tròng; cằm vuông (`before_01`) | Khối mặt anime mượt có hốc mắt, sống mũi thanh đọc rõ góc nghiêng, tròng mắt vẽ tay có vòng sáng/gradient sâu, tóc 3 lớp lọn uốn cong mềm ôm khuôn mặt | **NGHIÊM TRỌNG — BẮT BUỘC DỰNG LẠI** |
| **Trang phục & Vật liệu Naruto** | Texture `Naruto_Cloth_BaseColor.png` sinh bằng PIL dạng ô chữ nhật + hoa văn sóng `sin(x)*sin(y)`, lưới ngực phẳng, cổ áo thô, túi hông như cục cầu lơ lửng; da/vải/kim loại thiếu phân tách (`before_01`, `before_03`) | Áo khoác có nếp gấp vải, cổ cao tách lớp hở lưới trong, khóa kéo, đường may, băng đùi + bao kunai chi tiết, băng trán kim loại phay xước phản xạ riêng với vải/da | **NGHIÊM TRỌNG — BẮT BUỘC DỰNG LẠI** |
| **Skinning & Chuyển động** | Rách/gãy khớp vai ngay ở dáng đứng Idle (`before_01`), Sakura vẫn bị dáng T-Pose khi đánh (`before_06`), Naruto bị T-Pose ở Rừng Chết (`before_07`), animation tạo bằng công thức sin trong Python thiếu key pose trọng tâm & độ nảy cơ thể | Skinning liền mượt mọi tư thế cực đoan (giơ tay cao, cúi sâu, đá ngang, tung Rasengan); animation key pose thủ công 4 nhịp bước (Contact/Down/Passing/Up), tay đối nghịch chân, idle thở tự nhiên | **NGHIÊM TRỌNG — BẮT BUỘC DỰNG LẠI** |
| **Môi trường Phố Konoha** | Đại lộ là một dải mặt phẳng xám trắng trơ trụi, hai bên là bãi cỏ phẳng trống trải; nhà là hộp lặp màu phẳng; **cột sáng trắng Fast Travel chói lòa chắn giữa đường che mất Naruto (`before_04`)**; cây hình nón/cầu sơ sài; không có quán Ichiraku, đèn lồng, dây điện, vỉa hè, chậu cây, thùng hàng | Phố đá lát có vỉa hè/rãnh thoát nước, quán **Ichiraku Ramen** đầy đủ rèm noren/ghế quầy/đèn lồng/nồi bốc khói, nhà gỗ mái ngói nhiều chi tiết, cột gỗ treo dây điện & dây đèn lồng, cây tán lá nhiều lớp alpha-card, thùng/chậu cây/biển hiệu | **NGHIÊM TRỌNG — BẮT BUỘC DỰNG LẠI** |
| **Vách 7 Đời Hokage** | Vách đá xám bẹt mờ nhạt, hoàn toàn không đọc ra khuôn mặt 7 vị Hokage (`before_05`) | Phù điêu 7 khuôn mặt Hokage (I–VII) điêu khắc sắc nét kèm bảng số La Mã, đá phân tầng rêu phong stylized anime | **NGHIÊM TRỌNG — BẮT BUỘC THAY BẰNG PHÙ ĐIÊU THẬT** |
| **Ánh sáng, Bầu trời & Hạt môi trường** | Bầu trời 1 màu xanh bẹt không mây; màu sắc nhợt nhạt thiếu chiều sâu; **hạt lá Konoha bị lỗi render thành các ô vuông xanh lơ lửng trên trời (`before_01`, `before_04`, `before_05`)**; chưa có Post-Processing color grading | Skybox anime vẽ mây nắng vàng, ánh nắng chiều ấm, bóng mềm tiếp xúc, fog chiều sâu khí quyển, Post-Processing ACES/Neutral + Bloom ngưỡng cao nhẹ, lá rơi alpha chuẩn | **NGHIÊM TRỌNG — BẮT BUỘC NÂNG CẤP** |
| **Giao diện HUD / UI** | Khung chữ nhật xám đậm thô kiểu công cụ debug, font hệ thống trần, không có chân dung nhân vật hay icon kỹ năng anime | HUD phong cách anime sạch đẹp: khung chân dung Naruto vẽ tay, thanh HP/Chakra nghiêng mềm, cụm icon kỹ năng tròn có vòng hồi chiêu & phím tắt gọn | **CẦN THIẾT KẾ LẠI HOÀN TOÀN** |
| **Rừng Chết & Làng Cát (chỉ ghi nhận — chưa sửa ở lát cắt mẫu)** | Địa hình tam giác thô không texture, đá hộp xám (`before_07`, `before_08`) | Chờ sau khi lát cắt Naruto + Konoha được duyệt mới mở rộng sang từng vùng | *Tạm dừng, khóa phạm vi lát cắt mẫu* |

---

## 2. Kiểm Tra Nguồn Gốc Asset & Phân Loại Bắt Buộc Dựng Lại

| Asset / Hệ thống | Nguồn gốc hiện tại trong repo | Vấn đề gốc | Quyết định cho Lát Cắt Mẫu |
|---|---|---|---|
| **Naruto Hero Mesh & Rig** | `Tools/HeroAuthoring/build_hero_naruto.py` — dựng bằng ống/lưới công thức Python, ống tay tách rời khỏi vai, tóc nón giao cắt | Không đạt chuẩn nhân vật chính; rách vai & tóc thô | **XÂY LẠI MỚI HOÀN TOÀN** (sculpt/subdiv topology mượt trong Blender 5.2.3, kiểm tra trực quan từng góc & extreme pose) |
| **Naruto Textures (Face/Hair/Cloth)** | `Tools/HeroAuthoring/generate_naruto_textures.py` — vẽ công thức PIL (ô vuông phẳng + sóng sin) | Thiếu chiều sâu họa tiết, da/vải phẳng | **VẼ LẠI TEXTURE ANIME MỚI** (họa tiết vẽ tay độ phân giải 2K có gradient, nếp vải, mắt đa tầng, kim loại phay xước) |
| **Naruto 18 Animation Clips** | `author_all_18_animations()` trong `build_hero_naruto.py` — hàm toán học sin/cos cứng | Dáng Idle đơ chữ A, thiếu key pose trọng tâm & anticipation/follow-through | **CHỈNH KEY POSE THỦ CÔNG & CURVE MỚI** trong Blender, kiểm chứng 0.25× trong Unity |
| **Konoha Street, Houses, Foliage & Hokage Cliff** | `Assets/Map/Authoring~/exports/*.glb` (**Bản 01 cũ** chưa có texture, không đèn lồng/dây điện, không phù điêu 7 Hokage) bị `bake_unity_world_chunks.py` bỏ hết UV thành vertex color bẹt | Gây ra toàn bộ tình trạng đường trắng phẳng, nhà hộp & vách Hokage mờ tịt | **BỎ BẢN 01 CHO LÁT CẮT MẪU** — Trích xuất trực tiếp phù điêu 7 Hokage từ `konoha-relief.blend` (`39_Cliff_Relief`) + kết hợp tuyến phố Konoha dựng mới chuẩn Hero (Cổng → Phố lát đá → Quán Ichiraku Ramen → Cầu/Kênh → Quảng trường Tòa Hokage → Chân vách 7 Hokage) với texture 2K đầy đủ UV, Normal map, alpha-card tán lá nhiều lớp & hệ prop phố sống động |
| **Weather Leaf Particles** | `WeatherAndDayNightManager.cs` gán texture vào material không hỗ trợ alpha-clip/alpha-blend đúng kênh | Xuất hiện ô vuông xanh trên trời | **SỬA SHADER & MATERIAL HẠT MỚI** dùng `Naruto/AnimeVFXAlpha` chuẩn |
| **Fast Travel Shrine Beam** | Cột trụ trắng quá to sáng lòa ngay giữa đại lộ Konoha | Che mất nhân vật và phá bố cục phố | **THAY BẰNG CỘT ĐÈN ĐÁ SHINOBI THỰC TẾ** đặt gọn bên lề quảng trường (không chắn đường) |
| **HUD / UI** | `GameHUDAndMenusUI.cs` — hộp xám `Image` thô | Trông như giao diện debug | **THIẾT KẾ LẠI HUD ANIME MỚI** (`VerticalSliceAnimeHUD.cs`) với chân dung & bộ icon kỹ năng vẽ tay |

---

## 3. Khóa Phạm Vi Lát Cắt Mẫu Duy Nhất (Chờ Duyệt Trước Khi Nhân Rộng)
- **Chỉ làm 1 lát cắt duy nhất:** **Naruto (Shippuden 166cm mới)** + **1 tuyến Konoha hoàn chỉnh** (*Cổng Làng → Đại lộ lát đá & nhà phố có dây điện/đèn lồng/prop → Quán Ichiraku Ramen → Cầu qua kênh → Quảng trường Tòa Hokage → Chân vách 7 đời Hokage*) + **1 trận đấu mẫu** với đối thủ tại quảng trường.
- **Không sửa 49 nhân vật, không mở rộng làng khác** cho tới khi lát cắt này được bạn duyệt qua video gameplay 3–5 phút không cắt ghép + video chậm 0.25× + ảnh đối chiếu trước/sau cùng góc 1920×1080.
