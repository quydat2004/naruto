# Ánh sáng và không khí trong sáu làng

[Xem ảnh trực tiếp từ bản Windows](index.html) · [Mở thư mục game](../../Builds/NarutoOpenWorld_Win64/)

Mở `index.html` trong trình duyệt. Chọn **Trước** hoặc **Sau** để xem cùng tình huống ở hai bản. Góc máy khi di chuyển đã hạ từ 14° xuống 8° nên khung hình có giao diện sẽ thấy thêm mái nhà. Vị trí người đi đường và bóng mây thay đổi theo thời điểm chụp.

Sáu cặp ảnh 1920 × 1080 lấy từ các bài kiểm tra giao diện và kỹ năng ở mức Trung bình. Ảnh trước lấy từ `Logs/Release_20261229_184725`. Ảnh sau lấy từ `Logs/VillageRelease`. Nhóm 14 ảnh 1600 × 900 dùng camera riêng của bài kiểm tra `-vsatmosphere`. Mức Thấp, Trung bình và Cao dùng cùng góc máy tại Làng Lá, mặt sông và chân dung. Năm làng còn lại dùng mức Trung bình.

## Những chi tiết nên xem

- **Làng Lá** có bóng cây trên đường đá, cờ chuyển động và ánh sáng trên vai áo. Camera mới vẫn dùng cơ chế tránh tường và khóa mục tiêu hiện có.
- **Làng Cát và Làng Đá** dùng tông bụi ấm cùng các lớp đá phía sau vách làng. **Làng Mây** có nền núi phủ tuyết.
- **Làng Sương Mù** có đảo và tháp dẫn đường. **Làng Mưa** có phố ướt, mưa dày hơn và cụm tháp nối bằng đường ống. Các công trình ở đường chân trời chỉ làm cảnh, không có nội thất hoặc va chạm.
- **Cầu đỏ** ở mức Cao có viền bọt ở chân cầu và mép nước. Renderer sao chép độ sâu ngay sau khi vẽ vật thể đặc để nước dùng đúng khung hình hiện tại.

## Kiểm thử bản Windows

Unity 2022.3.62f3 đã tạo bản Win64 820,6 MB. Đã kiểm tra tệp dữ liệu của bản phát hành có cảnh `VerticalSlice_KonohaNaruto` và mở được cả 26 tệp PNG. Báo cáo trong `Logs/VillageRelease` ghi nhận 141 kiểm tra đạt.

| Nhóm | Đạt | Báo cáo |
| --- | ---: | --- |
| Giao diện, lưu và tiếp tục | 21/21 | `ui_qa_report.txt` |
| Di chuyển và chiến đấu | 39/39 | `movement_audit_report.txt` |
| Va chạm | 7/7 | `collision_qa_report.txt` |
| Cửa và nội thất | 9/9 | `door_interior_report.txt` |
| Làng và đường nối | 56/56 | `shinobi_world_qa_report.txt` |
| Kỹ năng | 9/9 | `skills.txt` |

Đã đối chiếu 20 cột cờ mới với tọa độ và bề rộng cửa trong `shinobi_world_doors.json`. Khoảng cách nhỏ nhất sau khi trừ nửa chiều rộng cửa và bán kính cột là 6,29 m. Phép đo này chỉ xét mặt bằng.

## Hiệu năng trên Intel UHD

| Bản chạy | FPS Thấp | FPS Trung bình | Tam giác mỗi khung hình Thấp | Tam giác mỗi khung hình Trung bình |
| --- | ---: | ---: | ---: | ---: |
| [Gốc](Baseline.json) | 12,90 | 8,67 | 1.713.750 | 2.273.941 |
| [Thử lần hai](Pass2.json) | 51,60 | 26,39 | 1.234.327 | 2.094.601 |
| [Thử lần ba](Pass3.json) | 28,56 | 16,67 | 1.224.109 | 2.065.300 |
| [Phát hành](Release.json) | 28,42 | 18,38 | 1.220.570 | 2.087.811 |

Ở bản phát hành, tốc độ tại phân vị 99 của thời gian dựng khung hình tương đương 18,32 FPS ở mức Thấp và 12,70 FPS ở mức Trung bình. So với bản gốc, số tam giác mỗi khung hình giảm 28,8% và 8,2%. FPS biến động mạnh ngay cả giữa các lượt vẽ lượng hình học tương đương. Mỗi bản chỉ được đo một lần, nên chưa thể quy toàn bộ chênh lệch FPS cho thay đổi mã nguồn.

Trên máy này nên bắt đầu với mức Thấp. Mức Trung bình giữ bóng mềm và nhiều chi tiết nhà hơn. Mức Cao dùng MSAA 4x, bóng 4096 px và lấy độ sâu để vẽ viền nước.

## Đo lại trên máy

Chạy `.\Tools\BuildAndTest.ps1` để build và kiểm thử. Để chỉ chụp ảnh hoặc đo tốc độ, chạy từng lệnh dưới đây trong PowerShell tại thư mục dự án và đợi game tự đóng trước khi chạy lệnh tiếp theo.

```powershell
$game = '.\Builds\NarutoOpenWorld_Win64\NarutoOpenWorld.exe'
$out = Join-Path (Get-Location) 'Logs\AtmosphereLocal'
New-Item -ItemType Directory -Force -Path $out | Out-Null
& $game -force-d3d11 -batchmode -vsatmosphere -vsout $out -logFile "$out\views.log" | Out-Null
& $game -force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -vsbench -vsout $out -logFile "$out\bench.log" | Out-Null
Get-Content "$out\vs_benchmark_metrics.json"
```

Benchmark tự đặt cửa sổ 1920 × 1080, tắt VSync, làm nóng 15 giây rồi đo 30 giây trên tuyến cổng nam tới quảng trường cho mỗi mức. Tỉ lệ kết xuất nội bộ là 75% và 86%. Đo tại Làng Lá trên Intel UHD và Core i5-1235U. Mức Cao chưa có phép đo FPS. Tải nền, nguồn điện và nhiệt độ có thể làm kết quả từng lượt thay đổi.

## Giới hạn hình ảnh

Nhìn gần vẫn thấy tán cây có cạnh, vải khá phẳng và ít biểu cảm trên mặt. Mô hình nhà và dáng người đi đường còn lặp lại. Cây và chi tiết nhỏ có thể đổi độ chi tiết đột ngột khi đi qua ngưỡng khoảng cách. Các ảnh chụp tĩnh chưa thể hiện độ mượt khi xoay camera và giao tranh.
