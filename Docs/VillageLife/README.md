# Naruto khám phá Làng Lá

[Xem video trong Unity](Konoha.mp4) · [Quán mì Open World](WorldCounter.png) · [Quán mì bản Konoha chi tiết](SliceCounter.png)

Bản Windows hiện dùng cảnh Konoha sáu làng. Ở cảnh Open World cũ, Naruto khởi hành một mình. Khi tải bản lưu có nhiều thành viên, game tìm HP và chakra theo mã nhân vật. Sau khi Naruto gục ngã, màn hình hồi sinh xuất hiện mà không chuyển điều khiển sang đồng đội. Đội hình bốn người vẫn dùng được trong các cảnh trình diễn và công cụ so sánh kỹ năng.

## Ghé thăm hai địa điểm

Từ cổng nam, đi về phía bắc theo đại lộ. Sạp trái cây nằm bên phải, gần Z = −118. Qua cầu, rẽ phải đến quán mì có rèm trắng và đèn lồng. Đứng trước quầy trong bản sáu làng và nhấn **G** để mua một phần mì với giá 120 Ryo. Khi mất máu, nhấn **H** để ăn mì và hồi tối đa 450 HP.

| Địa điểm | Open World | Konoha chi tiết |
| --- | --- | --- |
| Đầu bếp và người phụ quán | [Nấu mì](WorldChef.png) | [Nấu mì](SliceChef.png) |
| Hai khách ngồi ăn | [Gắp mì](WorldBite.png) | [Gắp mì](SliceBite.png) |
| Người bán và khách lựa trái cây | [Gian hàng](WorldStreet.png) | [Gian hàng](SliceStreet.png) |

Sạp trái cây là cảnh sinh hoạt. Bản Konoha chi tiết có các động tác tại cả hai địa điểm. Ở cảnh Open World cũ, phím G mở cửa hàng để chọn mua mì.

## Dựng hình và chuyển động

- [Bộ phận nhân vật và đạo cụ trong Blender](../../Tools/WorldAuthoring/VillageLife.blend) dùng chung bảng màu theo đỉnh. [Script dựng hình](../../Tools/WorldAuthoring/build_village_life.py) tạo lại file Blender và FBX cho Unity.
- [VillageLife.cs](../../Assets/Game/NPC/VillageLife.cs) đặt nhân vật theo từng phiên bản quầy và ghế, gộp đạo cụ tĩnh, tắt nhóm khi Naruto đi xa.
- [VillageResident.cs](../../Assets/Game/NPC/VillageResident.cs) tính tư thế tay theo vị trí muôi, khăn, đũa và trái cây. Nhịp ăn, nuốt, chớp mắt và quay đầu chạy trong Unity.
- [VillageLifeAudit.cs](../../Assets/Game/Benchmark/VillageLifeAudit.cs) chạy trong Unity Editor với `-batchmode -executeMethod NarutoGame.Benchmark.VillageLifeAudit.Run -villageqa`. Thêm `-villageSlice` để kiểm tra bản chi tiết hoặc `-villageVideo` để lưu 240 khung hình Open World. Các bản lưu thử nằm riêng trong `Logs/VillageTestSaves`.
- [Script xuất video](../../Tools/WorldAuthoring/preview_village_life.py) chạy với Blender 5.2 ở chế độ nền, xuất MP4 1280 × 720, 30 hình/giây, không có âm thanh.
