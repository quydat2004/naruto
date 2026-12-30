# Phòng thủ và phản đòn trong bản sáu làng

**[Xem bản cập nhật chiến đấu mới nhất](../CombatQA/index.html)**. Đỡ hoặc né đúng lúc rồi nhấn **K** trong 1,15 giây để đá phản kích miễn thể lực. Video và số đo dưới đây ghi lại lần chỉnh tư thế trước đó.

[Xem hai lượt đấu cạnh nhau](index.html) · [Video sau khi chỉnh](After.mp4) · [Video trước khi chỉnh](Before.mp4) · [Các động tác khác](../ActionQA/README.md)

## Thử trong game

Chạy `Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe`. Đi từ cổng Nam dọc đường chính đến chỗ đối thủ ở quảng trường.

| Thao tác | Điều cần quan sát |
| --- | --- |
| Tab hoặc nút chuột giữa | Khóa mục tiêu. Nhấn lại để bỏ khóa. |
| Giữ T hoặc Ctrl trái, dùng A/D rồi S/W | Đổi chân trụ khi bước ngang, lùi hoặc tiến. Khi đã khóa mục tiêu, thân người xoay theo đối thủ. |
| Giữ đỡ sớm | Khiên xanh lùi theo cánh tay. Đầu gối khuỵu nhẹ, hai tay vẫn che mặt. |
| Bắt đầu đỡ trong vòng 0,35 giây trước khi đòn tới | Ánh vàng lóe ở mặt khiên, hai tay đẩy ra và đối thủ bật lại. |
| Buông đỡ và nhận đòn | Ngực và đầu ngả ra sau, tay hạ xuống rồi trở về tư thế đứng. |
| Nhấn J hoặc chuột trái ba lần | Đấm trái, đấm phải rồi đá. Hai tay giữ thế sẵn sàng trong chốc lát sau chuỗi đòn. |

## Đo chuyển động

Cả hai lượt dùng cùng đường đi và cùng thời điểm nhập lệnh. Bài thử đưa đối thủ có sẵn đến gần nhân vật, tắt tuần tra và kỹ năng đặc biệt, mở tầm đánh ở ba thời điểm. Game tự xử lý sát thương, đỡ và phản đòn. Đối thủ có thể bước áp sát khi ra đòn. Bài thử chỉ bao phủ đoạn đường lát đá này.

| Số đo | Trước | Sau |
| --- | ---: | ---: |
| Góc lệch lớn nhất so với đối thủ khi bước | 179,89° | 4,13° |
| Quãng đường trung bình của mắt cá ít dịch chuyển hơn giữa hai khung | 46,35 mm | 0,75 mm |
| Mất máu khi đỡ thường / trúng trực tiếp | 5 / 31 | 5 / 31 |
| Đỡ đúng lúc / số đòn phản công trúng | 1 / 3 | 1 / 3 |

Đo góc từ khung 8 đến 79, tính từ 0. Phép đo mắt cá chọn 61 cặp khung từ khung 10 đến 79 có gốc nhân vật dịch chuyển trên 2,5 cm. Mỗi cặp dùng khoảng cách ngang nhỏ hơn trong hai mắt cá. Đây là chỉ báo trượt chân, chưa đo trực tiếp tiếp xúc giữa đế dép và mặt đường. [Số liệu trước](Before/duel.csv) · [Số liệu sau](After/duel.csv) · [Kết quả bản mới](After/duel.txt). Hai lỗi trong [báo cáo trước](Before/duel.txt) ghi lại việc quay lưng và phát hoạt ảnh trúng đòn khi đỡ.

## Nguồn và cách kiểm tra

- `Assets/Game/VerticalSlice/NarutoV2/Authoring~/ActionPass.blend` chứa 11 hoạt ảnh. Guard dài 1,2 giây lặp lại, Hit dài 26/60 giây. [Cách xuất từ Blender](../ActionQA/README.md#chỉnh-trong-blender-và-unity).
- `Assets/Game/Animation/GuardMotion.cs` đặt bàn chân theo địa hình và chỉnh cổ tay, hông sau khi Unity áp hoạt ảnh lên bộ xương. `EnemyAIController.cs` căn lúc bắt đầu đòn theo thời điểm tiếp xúc, giữ thời gian báo đòn 0,28 giây.
- Ghi trận bằng tham số `-screen-fullscreen 0 -force-d3d11 -skillqa -duelframes -skillout <thư_mục>`. Mỗi lượt có 270 ảnh 960 × 540 trong 9 giây mô phỏng. Video im lặng ở 30 khung hình/giây. Tốc độ phát video không dùng để đánh giá FPS khi chơi.
- Từ thư mục dự án, chạy `python -B Tools/HeroAuthoring/check_duel.py` với OpenCV để đọc lại hai video, số đo và các báo cáo. Ảnh rời và nhật ký được lưu ở `_Backups/DuelQA_20261229`. Khi có đủ ảnh JPG trong `Docs/DuelQA/After`, ghép lại bằng `blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P Tools/HeroAuthoring/encode_motion.py -- After DuelQA`.
