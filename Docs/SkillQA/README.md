# Hoạt ảnh kỹ năng Đội 7

[Xem video tám chiêu](Team7.mp4) · [Mở báo cáo OpenWorld](OpenWorld.txt) · [Mở báo cáo bản sáu làng](VerticalSlice.txt)

Trong OpenWorld, dùng **1–4** để đổi nhân vật. **E** dùng 40 chakra và hồi sau 5,5 giây. **Q** dùng 85 chakra và hồi sau 14 giây. Bản sáu làng chỉ có Naruto điều khiển được.

| Nhân vật | E | Q |
| --- | --- | --- |
| 1 · Naruto | [Rasengan](Naruto_E.png) gom gió về lòng bàn tay rồi bung thành các dải xoắn màu lam. | [Phân thân](Naruto_Q.png) kết ấn rồi mở tay, ba luồng sáng cam đánh dấu vị trí xuất hiện. |
| 2 · Sasuke | [Chidori](Sasuke_E.png) tụ sét ở tay trái trước khi lao tới. | [Chidori Stream](Sasuke_Q.png) dang tay phóng điện tím theo vòng tròn. |
| 3 · Sakura | [Đấm đất](Sakura_E.png) hạ trọng tâm, tung đá vụn và cánh hoa. | [Hồi máu](Sakura_Q.png) mở hai tay trên ấn hoa màu ngọc. |
| 4 · Kakashi | [Raikiri](Kakashi_E.png) đâm thẳng với lưỡi sét xanh ngọc. | [Kamui](Kakashi_Q.png) đưa tay lên trán và tạo xoáy đỏ tím hút các vệt sáng vào tâm. |

## Cách kiểm tra

Video dùng khung hình Unity ở 1280 × 720, 30 hình/giây, không thu âm. Camera kiểm tra xoay quanh nhân vật và ẩn giao diện. Khi chơi, camera vẫn do người chơi điều khiển.

Xem thêm [ảnh giao tranh trong OpenWorld](Group.png) và ảnh [Rasengan](Slice_E.png), [phân thân](Slice_Q.png) trong bản sáu làng.

Hoạt ảnh dùng các clip gốc của dự án làm nền. Mỗi chiêu có chuyển động tay, khuỷu và tư thế riêng do Unity tính trên bộ xương nhân vật. Phần vệt sáng dùng một lưới động cho mỗi nhân vật và tái sử dụng bộ đệm giữa các lần thi triển.

Bài kiểm tra gọi lệnh chiến đấu E và Q trong game, thử dùng lại ngay khi đang hồi, đo thời gian phát hiệu ứng và theo dõi độ cao cổ chân trong lúc ra đòn. Sau mỗi chiêu, bài kiểm tra xác nhận lưới vệt sáng đã được giải phóng khỏi khung hình. Các bài cuối thử kích hoạt liên tiếp, tạm dừng và dịch chuyển. Chạy lại với tham số `-skillqa -skillout <thư_mục_kết_quả>`. Thêm `-skillvideo` để xuất từng khung hình PNG. Dữ liệu lưu thử nằm trong thư mục riêng.

Các lần chạy bổ sung gồm [trận đánh nhóm OpenWorld](Checks/gate7_final_qa_report.json) và bốn nhóm kiểm tra bản sáu làng về [chuyển động và chiến đấu](Checks/movement_audit_report.txt), [va chạm](Checks/collision_qa_report.txt), [đường đi](Checks/shinobi_world_qa_report.txt) và [cửa](Checks/door_interior_report.txt).
