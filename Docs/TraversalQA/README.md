# Chuyển động và đường liên làng

Mở `Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe` rồi chọn **Bắt đầu**. Trong Unity, mở `Assets/Game/Scenes/VerticalSlice_KonohaNaruto.unity` để chơi đúng phiên bản này.

## Điều khiển

| Phím | Thao tác |
| --- | --- |
| WASD hoặc phím mũi tên | Di chuyển theo hướng camera |
| Alt trái hoặc Caps Lock | Giữ để đi bộ hoặc bật/tắt đi bộ |
| Shift trái | Chạy nhanh, giữ hướng vào tường để leo |
| Space | Nhảy, nhảy lần hai trên không hoặc bật khỏi tường |
| C | Lướt theo hướng di chuyển |
| M | Mở và đóng bản đồ |
| F | Mở hoặc đóng cửa khi thấy lời nhắc |

## Đi từ Làng Lá

Đi về phía nam qua cổng. Ở ngã rẽ đầu tiên, đi về phía tây để lên Làng Mưa hoặc Làng Đá, đi về phía đông để lên Làng Mây. Đi tiếp về phía nam tới ngã rẽ thứ hai để tới Làng Cát ở phía tây nam hoặc Làng Sương Mù ở phía đông nam.

Trên bản đồ, chọn làng rồi chọn một địa điểm trong **Ghim lối vào**. Mốc màu xanh chỉ vị trí trước cửa. Khoảng cách trên minimap đo theo đường thẳng. Khi tới phạm vi tương tác của cửa đã chọn, mốc tự xóa. Chọn lại địa điểm để bỏ ghim, hoặc nhấn Delete khi đang mở bản đồ. Chuột phải đặt mốc tự do.

## Kết quả kiểm thử Win64 ngày 28/12/2026

| Nhóm | Đạt |
| --- | ---: |
| [Chuyển động, camera và chiến đấu](Retest/movement_audit_report.txt) | 33/33 |
| [Va chạm](Retest/collision_qa_report.txt) | 7/7 |
| [Đường và dịch chuyển giữa các làng](Retest/shinobi_world_qa_report.txt) | 56/56 |
| [Cửa và nội thất](Retest/door_interior_report.txt) | 9/9 |
| [Giao diện và hồi sinh](Retest/ui_qa_report.txt) | 12/12 |
| **Tổng cộng** | **117/117** |

Cả 19 tuyến trên bản đồ đều chạy được theo hai chiều. Không có khung hình mất tiếp đất trong 38 lượt chạy. Bộ kiểm thử đếm 337 cửa và thử ra vào 18 địa điểm đại diện ở sáu làng. [Ảnh bản đồ khi ghim Học Viện](Final/UI/ui_13_entrance_pin.png).

### Các lỗi tìm được khi mở rộng bài kiểm tra

- [Trước khi sửa đường](Retest/Before/shinobi_world_qa_report.txt), hai quầy hàng chắn lối ngang chợ và đường phía nam. Đã dời hai quầy và biển chỉ đường, giữ va chạm với vật thể. Tuyến qua cổng giờ nối hai hiên ngoài nhà gác, tránh đặt nhân vật trong cửa đóng.
- [Trước khi sửa chuyển động](Retest/Before/movement_audit_report.txt), nhân vật đi bộ với nửa hành trình cần điều khiển tăng lên 4,50 m/s sau cú lướt. Tốc độ sau khi sửa là 0,98 m/s. Đi bộ trên nước giảm từ 4,50 xuống 1,95 m/s, bằng tốc độ đi bộ trên đất.
- Khi đảo hướng 180° ở bước mô phỏng 60 FPS, tốc độ xoay cực đại giảm từ 3.315 xuống 1.039 độ/giây. Bài kiểm tra cũng đo góc còn lệch ở 20 và 30 FPS. Đây là các bước thời gian mô phỏng, không phải FPS đo trên máy.
- Nhịp bước theo chu kỳ hoạt ảnh. Bài kiểm tra đo biên độ hai cổ chân và đếm tiếng bước trong hai giây ở từng tốc độ. Xem ảnh từ Unity khi [đi bộ](Retest/unity_walk_02.png), [chạy thường](Retest/unity_jog_02.png) và [chạy nhanh](Retest/unity_run_03.png).

## Bản OpenWorld

`Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe` chạy từ MainMenu vào OpenWorld_Shinobi. Bản này dùng địa hình và vị trí các làng riêng.

- Bộ kiểm tra mở khóa từng điểm dịch chuyển rồi dùng đầu vào mô phỏng để chạy 1,5 giây từ mỗi điểm ở 15 vùng. Kiểm tra vị trí đến, độ dịch chuyển theo phương ngang, thay đổi độ cao và trạng thái tiếp đất. [Kết quả từng vùng](Retest/region_travel.txt).
- Dịch chuyển đặt nhân vật chính vào đúng điểm đến và đặt lại đà chuyển động. Đồng đội được đặt theo độ cao mặt đất tại chỗ. So sánh cột sáng [trước](Retest/Before/02_release_konoha_gameplay.png) và [sau khi dời](Retest/02_release_konoha_gameplay.png).
- Trận đánh nhóm dùng năm đối thủ, có thử tung chiêu sét liên tiếp. Khi chưa trúng đòn hoặc sau sáu giây, đối thủ dùng nguyên tố gốc để tính phản ứng.
- Bộ kiểm tra gọi trực tiếp chức năng đổi nhân vật, mua đồ, nâng cấp và học kỹ năng. Tiến trình bảy chương được mô phỏng bằng sự kiện hoàn thành mục tiêu. Sau khi lưu và tải lại, bài kiểm tra so sánh cấp độ, tiền và tỷ lệ bản đồ đã mở. [Báo cáo OpenWorld](Retest/gate7_final_qa_report.json).

Các phép thử có phạm vi tuyến đường, điểm đến và tình huống cụ thể. Chúng chưa bao phủ mọi vị trí ngoài đường, mọi căn nhà hoặc một lượt chơi thủ công trọn cốt truyện.

## Hiệu năng ở 1920 × 1080

Máy thử dùng Core i5-1235U và Intel UHD Graphics. Mỗi mức đồ họa dùng tỷ lệ dựng hình riêng. [Phép đo bản sáu làng](Retest/vs_benchmark_metrics.json) chạy trên trục từ cổng nam Làng Lá đến quảng trường, với 15 giây làm nóng và 30 giây đo cho mỗi mức.

| Mức đồ họa | FPS trung bình | FPS thấp 1% | Thời gian mỗi khung hình |
| --- | ---: | ---: | ---: |
| Thấp | 61,42 | 51,76 | 16,28 ms |
| Trung bình | 48,28 | 43,46 | 20,71 ms |

Với OpenWorld ở mức Thấp, lượt cuối đạt trung bình 86,44–96,94 FPS tại năm địa điểm và 69,08 FPS khi [đánh nhóm](Retest/03_release_group_combat_vfx.png). Khi cập nhật sương mù, trung bình đạt 76,55 FPS nhưng mức thấp 1% chỉ đạt 28,84 FPS. Có thể cảm thấy khựng trong những khung hình này.

Các lượt OpenWorld dao động mạnh. [Lượt trước khi sửa](Retest/Before/gate7_final_qa_report.json) chỉ đạt khoảng 20 FPS khi đánh nhóm. Ở mức Thấp, game bỏ phần đổ bóng của các khối địa hình hoặc công trình từ 50.000 tam giác trở lên. Số tam giác tại Làng Lá giảm từ 1,93 triệu xuống 1,19 triệu. Chưa thể quy toàn bộ chênh lệch FPS cho thay đổi này. Phép đo sương mù mới tách riêng việc chụp ảnh nên không so sánh trực tiếp với lượt cũ.

## Kiểm tra lại

Build Win64 bằng `Tools/Naruto/Vertical Slice - 2. Build Standalone Windows64`. Từ thư mục gốc của dự án, chạy trong PowerShell

```powershell
$game = 'Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe'
$out = (New-Item -ItemType Directory -Force -Path 'Docs/TraversalQA/Local').FullName
& $game -batchmode -nographics -vsmovetest -vscollisiontest -vsworldtest -vsdoortest -vsout $out -logFile "$out/player.log" | Out-Null
& $game -screen-fullscreen 0 -vsuitest -vsloco -vsout $out -logFile "$out/ui.log" | Out-Null
```

Lần chạy thứ hai cần cửa sổ đồ họa để kiểm tra chuyển đổi chế độ hiển thị và chụp ảnh. Mỗi nhóm ghi kết quả vào tệp `*report.txt`. Bài chạy liên làng dùng đầu vào mô phỏng ở 20 FPS và hồi thể lực để đo độ thông suốt từng đoạn đường. Các bài kiểm tra thể lực dùng cơ chế tiêu hao và hồi phục bình thường.

Nếu chỉnh đường trong `Tools/WorldAuthoring/export_shinobi_world_villages.py`, có thể xuất riêng phần đường bằng Blender với tham số `-- --highways-only`. Cập nhật các điểm rẽ trong `VerticalSliceAnimeHUD.Routes` cùng lúc để bản đồ và bài kiểm tra đi theo đúng tuyến.

Chạy hai phép đo riêng để tránh tranh tài nguyên đồ họa. Lệnh OpenWorld ghi dữ liệu lưu thử vào `TestSaves` trong thư mục kết quả.

```powershell
& $game -screen-fullscreen 0 -vsbench -vsout $out -logFile "$out/bench.log" | Out-Null
$world = 'Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe'
& $world -screen-fullscreen 0 -gate7qa -gate7out $out -logFile "$out/world.log" | Out-Null
```
