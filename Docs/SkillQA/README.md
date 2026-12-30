# Hoạt ảnh kỹ năng Đội 7

## Hiệu ứng và âm thanh trong bản sáu làng

Chơi Naruto bằng **E** và **Q**. Vòng ngoài xuất hiện lúc đòn có hiệu lực, tâm nằm cách nhân vật 1,25 m về phía trước. Vệt sáng lan ra sau đó chỉ là hiệu ứng, không gây thêm lần sát thương thứ hai. Trong **F6**, đòn phản công của đối thủ vẫn chỉ nhắm vào người vừa đánh họ.

| Rasengan · 4,4 m | Ảnh Phân Thân · 7,2 m |
| --- | --- |
| ![Gió xoắn trên mặt đường](Impact/Naruto_E_Wide.png) | ![Ấn triệu hồi ba phân thân](Impact/Naruto_Q_Wide.png) |

| Naruto | Sasuke | Kakashi |
| --- | --- | --- |
| ![Rasenshuriken](Impact/Naruto_Cast.png) | ![Hào Hỏa Cầu](Impact/Sasuke_Cast.png) | ![Lôi Truyền](Impact/Kakashi_Cast.png) |

[Kéo thanh so sánh trước và sau, xem ảnh và nghe từng chiêu](Impact/index.html)

## Đọc vùng chiêu khi đấu tập

- Vòng sáng dưới đất bám mục tiêu trong lúc đối thủ kết ấn. Từ khi chiêu được phóng, vòng đứng yên. Bạn có thể bước ra ngoài hoặc dùng né đúng lúc.
- Hồi Thiên và Thần La Thiên Chinh lan từ người thi triển. Đòn đá của Rock Lee nhắm vào vị trí đã chốt. Hiệu ứng hất văng chỉ xảy ra khi đòn đánh trúng.
- Đòn E/Q và các đòn cận chiến kiểm tra vật cản giữa nhân vật và mục tiêu. Vòng tròn biểu diễn bán kính tối đa, tường vẫn có thể che chắn. Nhân vật khác và vùng kích hoạt nhiệm vụ không chặn đòn.
- Khi tung E/Q, ánh sáng và cỏ phản ứng theo sóng chiêu. Người đi đường gần trận đấu sẽ tránh ra theo đường đi của họ.

| Itachi · Thiên Chiếu | Gaara · Sa Phược Cữu |
| --- | --- |
| ![Lửa đen quanh chân](Impact/Itachi_Cast.png) | ![Dải cát xoáy](Impact/Gaara_Cast.png) |

## Âm thanh

Trong **Cài đặt → Âm thanh & Camera**, dùng **Âm thanh chiêu thức** để chỉnh âm tụ lực, ra chiêu và phản công. **Hiệu ứng khác** điều chỉnh bước chân, môi trường và các đòn đánh thông thường. Game không phát nhạc nền hay giọng nói.

- Rasengan, Chidori và Raikiri bắt đầu tụ âm trước khi tung đòn 0,33 giây. Nếu động tác bị ngắt, tiếng tụ dừng ngay và không phát tiếng ra chiêu.
- Ảnh Phân Thân phát ba tiếng khói liên tiếp khi ba phân thân xuất hiện. Đòn đấm của Sakura dùng tiếng đá vụn, hồi phục dùng âm lấp lánh. Chidori Stream phóng điện nhiều nhịp, Kamui có tiếng hút vào tâm xoáy.
- 49 đòn đấu tập dùng chung các nhóm âm theo loại chiêu. Âm phóng chiêu chạy lúc kết ấn xong, âm va chạm chỉ chạy khi xác nhận trúng. Tốc độ đòn quyết định khoảng cách giữa hai tiếng, từ 0,06 đến 0,38 giây.

Bộ 24 tệp WAV trong `Assets/Game/Resources/Audio/Skills` được cắt, phối và cân âm từ hai bản hiệu ứng không lời tạo bằng Sound. Có 8 âm ra chiêu Đội 7, 8 âm bổ sung theo nhóm phản đòn, 2 âm tụ lực và 6 âm va chạm.

## Bản Windows sáu làng trước đây

[Xem bản mới có kết ấn trước khi ra chiêu](../HandSeals/README.md). Video và ảnh so sánh bên dưới ghi lại lần nâng cấp hiệu ứng trước đó.

[So sánh trước và sau](index.html) · [Xem video E và Q](Skills.mp4) · [Kết quả kiểm tra](Skills.txt)

**E** gom các luồng gió lam về tay phải rồi đẩy chúng ra thành sóng xoắn. **Q** mở ấn vàng dưới chân và triệu hồi ba phân thân. Các bản sao có viền hổ phách và vào thế thủ trước khi áp sát. Mỗi phân thân gây 48 sát thương vào thời điểm ra đòn nếu đối phương còn trong tầm và đường đánh không bị chắn.

Chạy `.\Tools\BuildAndTest.ps1 -SkillVideo` để dựng bản Win64, kiểm tra đòn phân thân và ghi 112 khung hình vào thư mục kết quả trong `Logs`. Video dùng mức Cao và camera kiểm thử. Ảnh so sánh E/Q dùng mức Trung bình, ảnh chân dung dùng mức Cao.

## Cảnh OpenWorld và video Đội 7 trước đây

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
