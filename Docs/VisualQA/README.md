# Hiệu ứng và độ nét trong bản sáu làng

[Mở ảnh so sánh](index.html) trong trình duyệt. Kéo vạch giữa để chuyển giữa ảnh cũ và mới. Dùng danh sách **Bản mới** để đổi mức đồ họa. Có 10 góc hoặc thời điểm, mỗi góc gồm ảnh gốc và ba ảnh sau cập nhật.

## Chọn mức đồ họa

Mở `Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe`. Vào **Cài đặt → Hiển thị & đồ họa** từ menu chính hoặc bấm **Esc** khi chơi. Chọn **Chất lượng đồ họa** trước, sau đó chỉnh **Tỉ lệ kết xuất**. Đổi mức chất lượng sẽ đặt lại tỉ lệ theo mức vừa chọn.

| Chế độ | Cách dùng |
| --- | --- |
| Trung bình 86% | Mặc định cho máy mới. Dùng FSR 1.0 để phóng và làm nét trên GPU hỗ trợ. Thử 100% khi thấy chữ trên biển hiệu hoặc viền mái còn mờ. |
| Cao 100% | Kết xuất theo độ phân giải màn hình, bóng chính 4096, SMAA High và cấu hình MSAA 4x. |
| Cao 125–150% | Kết xuất ảnh lớn rồi thu nhỏ. Ở màn hình 1920 × 1080, mức 150% tương ứng 2880 × 1620, gấp 2,25 lần số điểm ảnh ở mức 100%. Nếu xoay camera bị giật, giảm tỉ lệ trước. |

## Thay đổi trong game

- **E** tạo lõi Rasengan có các dòng xoáy, viền sáng và sợi gió chạy ngược chiều. Một khối cầu thay cho cụm 12 dải xoáy cũ. Vệt chém và vòng ấn dùng bộ lọc mép theo kích thước trên màn hình.
- **Q** tạo vòng ấn tại ba vị trí phân thân dự kiến, có tia sáng và khói gọn hơn. Gần chướng ngại, vị trí thực của phân thân có thể dịch khỏi vòng. Dữ liệu hình dạng khói dùng chung, tránh khởi tạo hai mảng cho mỗi điểm ảnh khi tạo texture 384 × 384.
- **Kênh nước** nhận bóng cầu và ánh sáng theo gợn sóng. Mặt nước gần chân có gợn tròn khi nhân vật di chuyển. Màu gỗ, sơn đỏ và ánh sáng trong bóng râm đã được điều chỉnh.
- **Kiến trúc** có sáu đoạn đường lát nối sân với phố, lọc texture ở góc xiên và 28 khối va chạm sàn, lan can tại 14 ban công. Xem [nguồn Blender và quy trình dựng](../ArchitectureQA/README.md).

## Kết quả và phạm vi kiểm thử

Bản Win64 đạt 105/105 mục di chuyển, va chạm, hành trình và cửa, cùng 12/12 mục giao diện. Mỗi cấu hình đồ họa được chụp lại đạt 9/9 mục kiểm tra kỹ năng, vật lý và thiết lập. 40 tệp ảnh đọc được ở 1920 × 1080. Cả 30 cặp so với ảnh gốc đều có thay đổi.

Bản Windows dùng scene `VerticalSlice_KonohaNaruto`. Các shader và lớp hiệu ứng dùng chung có thể ảnh hưởng bản OpenWorld. Chưa build lại hoặc kiểm thử riêng phần chơi OpenWorld trong lượt này.

Các ảnh 1920 × 1080 được Unity ghi từ camera vào RenderTexture trên Intel UHD, Direct3D 11. Ảnh cũ dùng Trung bình 86%. Thời điểm lấy mẫu kỹ năng cố định theo từng khung ở 30 Hz. Hạt, lá và pha sóng có thể khác giữa các lần chạy. Tỉ lệ 150% dùng phép thu nhỏ của URP dù cấu hình bộ lọc phóng vẫn ghi FSR. Ảnh ngoài màn hình không xác minh MSAA của màn hình chơi hoặc FPS thực tế.

[Chín góc kiến trúc ở bản mới](../ArchitectureQA/index.html?updated) so sánh cùng cảnh khi tắt và bật phần dựng bổ sung. Ở mức Trung bình, khung đích 1600 × 900, [thời gian dựng camera](Arch/render_ms.csv) khi bật kiến trúc có trung vị 8,39 ms, dao động từ 7,32 đến 17,27 ms. Mỗi góc đo một lượt gồm 6 khung làm nóng và 36 khung tính giờ, có đọc lại điểm ảnh để chờ GPU. Số liệu chỉ dùng để so sánh các góc máy tĩnh. Đã loại bài đo FPS trong cửa sổ ẩn vì Unity báo 0 lệnh vẽ và 0 ms GPU.

Bài chạy thẳng đầu tiên kẹt gần vị trí tuần tra trên đại lộ. Chạy riêng đạt [56/56](Route/shinobi_world_qa_report.txt). Trong bài đo đường cuối, đối thủ được đặt bên cạnh tuyến rồi trả lại vị trí cũ. Vị trí đối thủ khi chơi được giữ nguyên. Bài di chuyển có kiểm tra riêng khi lao vào đối thủ. Kiểm tra ban công dùng tia va chạm từ phía trên, chưa thử nhảy lên từng ban công.

| Báo cáo | Phần được kiểm tra |
| --- | --- |
| [Trung bình](After/skills.txt) · [Cao 100%](Native/skills.txt) · [Cao 150%](High/skills.txt) | Cấu hình kết xuất, shader, va chạm ban công, E/Q, chakra, hồi chiêu, tạm dừng, dọn hiệu ứng khi dịch chuyển |
| [Di chuyển](Gameplay/movement_audit_report.txt) · [Va chạm](Gameplay/collision_qa_report.txt) | Điều khiển và vật cản |
| [Sáu làng](Gameplay/shinobi_world_qa_report.txt) · [Cửa](Gameplay/door_interior_report.txt) | Hành trình hai chiều, dịch chuyển, cửa và nội thất |
| [Giao diện](UI/ui_qa_report.txt) · [Ảnh cài đặt](UI/ui_02_settings_display_1080p.png) | Trạng thái menu, cài đặt, bản đồ, HUD và hồi sinh |

Để đối chiếu lại toàn bộ ảnh và báo cáo, chạy `python Tools/WorldAuthoring/check_visual_qa.py` từ thư mục gốc với Pillow. Để chụp lại, chạy game với `-force-d3d11 -screen-fullscreen 0 -skillqa -skillframes -skillout <thư_mục_mới>`. Thêm `-skillhigh` cho Cao 100% hoặc `-skillsuper` cho Cao 150%.
