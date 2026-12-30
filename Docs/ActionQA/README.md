# Chuyển động nhân vật trong bản sáu làng

**[Xem bản cập nhật thể thuật mới nhất](../CombatQA/index.html)**. Video và số đo dưới đây ghi lại lần chỉnh chuyển động trước đó.

[Mở trình so sánh](index.html) hoặc xem [video mới](After.mp4) và [video cũ](Before.mp4). Mỗi video dài 9 giây, 960 × 540, 30 khung hình/giây, không có âm thanh. Chọn một động tác để xem lặp hoặc dùng nút −1 và +1 để xem từng khung.

## Thử trong game

Chạy `Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe`. Chọn **Bắt đầu** và đi dọc đại lộ từ cổng Nam.

| Phím | Quan sát |
| --- | --- |
| Chuột trái hoặc J ba lần | Đấm trái, đấm phải rồi đá thẳng. Cánh tay còn lại giữ thế thủ, hông xoay trước vai. Vệt sáng bám theo tay hoặc cổ chân. |
| K | Đá quét từ ngoài vào. Tay mở ra để cân bằng và chân trái làm trụ. Đòn này tốn 20 thể lực. |
| R | Rút kunai lên cạnh đầu, vung tay và phóng dao. Khi đang ra đòn, lệnh ném dùng cùng bộ đệm với lệnh đánh. |
| Giữ T hoặc Ctrl trái | Hai tay nâng lên che mặt. Khi đi chậm, chân vẫn bước và hai tay giữ thế thủ. |
| WASD, Alt trái, Shift trái | Đi bộ, chạy và tăng tốc. Khi thả phím sau khi chạy, đầu gối khuỵu nhẹ để giảm đà. |
| C | Lao thấp khi đi thẳng. Đổi hướng hoặc giữ thế thủ khi bắt đầu để dùng tư thế né. Né lúc đang lấy đà có thể hủy đòn trước khi chạm. |
| Space | Nâng gối khi nhảy, duỗi chân khi rơi. Khi đứng yên, nhân vật nhún xuống lúc chạm đất. Nếu tiếp tục di chuyển, nhân vật trở về nhịp chạy. |

## Dữ liệu và kiểm tra

Các khung hình lấy từ camera của bản Windows trên cùng con đường với cùng chuỗi lệnh. Bài ghi đặt bước thời gian mô phỏng là 1/60 giây và xuất ảnh cách một bước. Đây là kiểm tra tư thế và thời điểm, chưa đo tốc độ khung hình khi chơi.

- [Kết quả động tác](After/actions.txt) gồm tầm với tại bốn lần kiểm tra đòn, ném dao, phòng thủ, nhảy, né, hủy đòn và dọn hiệu ứng.
- [Dữ liệu trước](Before/joints.csv) và [sau](After/joints.csv) ghi vị trí cổ tay, cổ chân, hông và đầu theo hệ tọa độ nhân vật. Cột `miss` tăng khi game xét đòn đánh trong khoảng trống. Các số đo là khoảng cách từ gốc nhân vật dọc theo hướng nhìn, không phải bán kính gây sát thương.
- [Di chuyển](Gameplay/movement_audit_report.txt), [va chạm](Gameplay/collision_qa_report.txt), [hành trình](Gameplay/shinobi_world_qa_report.txt), [cửa](Gameplay/door_interior_report.txt) và [kỹ năng E/Q](Skills/skills.txt) được kiểm tra riêng. Bài hành trình đặt đối thủ bên cạnh đường đo, bài di chuyển có kiểm tra va chạm với đối thủ.

### Độ vươn của tay và chân lúc game xét đòn

| Động tác | Trước | Sau |
| --- | ---: | ---: |
| Đấm trái | −0,005 m | 0,674 m |
| Đấm phải | 0,025 m | 0,665 m |
| Đá cuối combo | 0,154 m | 0,764 m |
| Đá mạnh | 0,196 m | 0,781 m |

Giá trị âm ở đòn đầu nghĩa là cổ tay còn ở phía sau gốc nhân vật khi game xét đòn. Bài đo dùng khoảng trống để tránh hiệu ứng dừng hình khi trúng mục tiêu.

## Chỉnh trong Blender và Unity

Nguồn là bộ xương nhân vật V2 có sẵn. Tệp `Assets/Game/VerticalSlice/NarutoV2/Authoring~/ActionPass.blend` hiện lưu 11 hoạt ảnh, gồm cả Guard và Hit trong [lần chỉnh phòng thủ tiếp theo](../DuelQA/index.html). Trong NLA Editor, bật riêng track cần xem và chỉnh khoảng khung cho phù hợp. Mặc định là Combo1. Mẫu gốc và các chuyển động cũ vẫn nằm trong `Naruto_Hero_V2.blend`.

Chạy `blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P Tools/HeroAuthoring/bake_action_pass.py` để tạo lại ActionPass.blend và ActionPass.fbx từ mã. Lưu bản riêng nếu đã sửa tay. Trong Unity chọn **Tools → Naruto → Animation → Refresh V2 action clips**, sau đó build bản Vertical Slice Win64. Phần hiệu chỉnh sau khi nhập xương, biến thể đá quét và vệt sáng ở `Assets/Game/Animation/ActionMotion.cs`. File Blender dùng chung chuyển động Combo3 cho cả hai kiểu đá.

Có thể ghi lại bài đo với `-screen-fullscreen 0 -force-d3d11 -skillqa -actionframes -skillout <thư_mục>`. Các ảnh rời của lần chạy này được lưu trong `_Backups/ActionQA_20261229`. Tệp `Tools/HeroAuthoring/encode_motion.py` dùng Blender để ghép bộ 270 ảnh JPG trong thư mục Before hoặc After, chọn bằng đối số `-- After`. Chạy `python Tools/HeroAuthoring/check_action_pass.py` với OpenCV để kiểm tra hai video, thời điểm đòn đánh và báo cáo.

Các clip mới được gắn vào bộ điều khiển V2. Đối thủ và phân thân dùng chung bộ điều khiển cũng nhận các clip đó. Hiệu chỉnh tay chân và vệt sáng theo đường đi của xương áp dụng cho nhân vật đang điều khiển. Bản OpenWorld có nhân vật và bộ điều khiển khác, chưa được kiểm thử trong đợt này.
