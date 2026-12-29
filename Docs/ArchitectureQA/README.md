# Kiến trúc sáu làng

Chạy `Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe` và chọn **Bắt đầu**. Từ cổng Nam đi về phía bắc. Căn hộ ở bên trái và cửa hàng nhẫn cụ ở bên phải. Đi tiếp sẽ tới võ đường và học viện. Dùng **F** để mở cửa, **M** để xem bản đồ.

[Mở bộ ảnh so sánh](index.html) bằng trình duyệt trên máy. Chọn một trong chín góc chụp và kéo vạch trắng. Mỗi cặp dùng cùng camera trong bản Win64, lần lượt tắt và bật prefab mới. Thời tiết và hạt bụi có thể thay đổi giữa hai ảnh.

## Những gì thay đổi

| Vị trí | Phần đã dựng trong Blender |
| --- | --- |
| Cổng Nam và trục đường chính | Hai trạm gác, căn hộ, cửa hàng nhẫn cụ, võ đường, học viện. Bốn mặt ngoài, hiên, kèo và đầu hồi, ốp gỗ, sân lát đá theo địa hình và đèn sân. |
| Ba khu dân cư Làng Lá | 237 mặt tiền tầng trệt theo chiều rộng thật của tường, mái che, cửa giấy, đèn lồng và bồn hoa. Cửa sổ tầng cao và mái được phủ họa tiết theo bề mặt có sẵn. |
| Dinh và quán mì ở Làng Lá | Chi tiết lối vào và các ô cửa, mái phù hợp. Giữ hình khối đặc trưng và phần nội thất của dự án. |
| Làng Cát, Sương Mù, Mây, Đá, Mưa | 92 công trình được làm lại bốn mặt. Có các biến thể mái vòm và trụ, gỗ và ngói xanh, tường đá, đường ống và dải đèn. |

Tất cả 337 cửa vẫn do `KonohaDoorManager` quản lý. Bản cập nhật bổ sung 6 lối đi từ sân ra đường và 28 khối va chạm cho sàn và lan can của 14 ban công. Mái che và chi tiết trang trí nhỏ vẫn chỉ dùng để hiển thị. Khi máy quay hoặc người chơi áp sát tường có thể đi xuyên các chi tiết nhô ra. Mô-đun lặp lại ở các nhà cùng loại.

## Rà soát dự án

Dự án chạy Unity 2022.3.62f3 và có hai bản đồ riêng. Scene `Assets/Game/Scenes/VerticalSlice_KonohaNaruto.unity` dùng các FBX của sáu làng, điều khiển nhân vật Naruto có sẵn và hệ thống cửa. Đó là scene nhận nâng cấp. Có thể bật hoặc tắt `Konoha_VerticalSlice_World/VillageStreets` để đối chiếu ngay trong Editor.

Build Settings mặc định vẫn vào `MainMenu` và `OpenWorld_Shinobi`. Bản này dùng dữ liệu thế giới, hệ thống đội hình, nhiệm vụ, lưu game và tọa độ riêng. Đã đối chiếu danh sách và giải nén kiểm tra 574 gói, gồm 257 địa hình, 221 cây cối, 54 đường, 26 làng theo các mức chi tiết, 13 điểm quan tâm và 3 nước. Việc kiểm tra xác nhận cấu trúc tệp và số tam giác. Chưa chuyển kiến trúc sang bản này hoặc chơi lại cốt truyện.

Hai điểm có thể gây khựng trong OpenWorld là đọc và giải nén đồng bộ ở `WorldChunkLoader.LoadChunk`, cùng việc nạp lại toàn bộ texture sương 2048 × 2048 ở `FogOfWarSystem.UploadTextureImmediate`. Cần đo riêng khi di chuyển qua ranh giới vùng. Các hệ thống này, nhân vật, chiến đấu, nhiệm vụ và file lưu được giữ nguyên.

## Chi phí hiển thị

[Thống kê Blender](geometry.json) ghi 381.586 tam giác bổ sung trên toàn bộ sáu làng trước khi loại bỏ chi tiết ở xa. Trong đó có 173.706 tam giác của kiến trúc và 207.880 tam giác của nhóm chi tiết gần. Unity dùng 316 cụm, một vật liệu URP và một bảng họa tiết 2048 × 2048. Các cụm chi tiết mới nhận bóng và không tự đổ bóng.

Mỗi cụm có một LODGroup. Với góc nhìn dọc 54° và LOD Bias 1, nhóm chi tiết nhỏ biến mất ở khoảng 38 m và nhóm mặt ngoài ở khoảng 84 m tính từ tâm cụm. Mức Trung bình và Cao giữ chi tiết lâu hơn. Khi chuyển ngưỡng có thể thấy chi tiết xuất hiện đột ngột. Mô hình gốc vẫn đảm nhiệm hình dáng nhìn xa, va chạm và nội thất.

## Kết quả trên Windows 64-bit ở lần dựng kiến trúc đầu tiên

[Ảnh và kiểm thử sau khi nâng cấp hiệu ứng](../VisualQA/README.md) được lưu riêng. Số liệu và ảnh so sánh bên dưới có trước lần bổ sung đường lát đá và va chạm ban công.

Build ngày 28/12/2026 thành công. Unity ghi 19,5 MB cho mesh và 2,7 MB cho bảng họa tiết trong bản build. Đã kiểm tra cả 18 ảnh có nội dung và có thay đổi ở mỗi cặp.

| Nhóm kiểm thử tự động | Đạt |
| --- | ---: |
| [Di chuyển và hoạt ảnh](Gameplay/movement_audit_report.txt) | 33/33 |
| [Va chạm](Gameplay/collision_qa_report.txt) | 7/7 |
| [Hành trình sáu làng](Gameplay/shinobi_world_qa_report.txt) | 56/56 |
| [Cửa và nội thất](Gameplay/door_interior_report.txt) | 9/9 |

Các bài thử dùng tuyến và công trình mẫu. Chưa đi thử thủ công qua từng cửa trong số 337 cửa.

Đo trên Intel UHD, Direct3D 11, mức Trung bình, khung đích 1600 × 900. Mỗi góc máy được dựng 6 lần để làm nóng và 36 lần để tính trung bình, có đọc lại một điểm ảnh để chờ GPU. Bảng dùng trung vị của [lượt 1](Views/render_ms.csv), [lượt 2](Views/render_ms_2.csv) và [lượt 3](Views/render_ms_3.csv). Mỗi lượt tắt và bật kiến trúc trong cùng bản game. Chi phí tăng thêm có trung vị 0,61 ms trên chín góc máy. Phép đo chỉ tính camera tĩnh, chưa bao gồm toàn bộ vòng lặp khi chơi. Đã loại số FPS đo lúc cửa sổ ẩn bỏ qua dựng hình.

| Góc máy | Tắt chi tiết (ms) | Bật chi tiết (ms) |
| --- | ---: | ---: |
| Căn hộ | 7,44 | 8,75 |
| Học viện Làng Lá | 9,17 | 10,07 |
| Cửa hàng nhẫn cụ | 8,52 | 9,62 |
| Nhà ven cầu | 13,71 | 15,95 |
| Xưởng rối | 6,01 | 6,27 |
| Học viện Làng Sương Mù | 5,17 | 5,77 |
| Thư viện | 5,13 | 5,22 |
| Lò rèn | 5,77 | 5,82 |
| Tháp tình báo | 4,67 | 5,03 |

Góc nhà ven cầu tốn thời gian nhất và có mức tăng cao nhất, 2,24 ms. Đường đá cũ nối sân học viện vẫn có vài mảng cỏ ở mép tiếp giáp. Xem [ảnh học viện](Views/Konoha_Ninja_Academy_after.png) và [ảnh nhà ven cầu](Views/House_Hero_BridgeLeft_after.png).

## Dựng lại và kiểm tra

- [File Blender trên máy](../../Assets/Map/Authoring~/build/VillageArchitecture.blend) có collection **Street architecture**, kèm nhà và địa hình gốc làm đối chiếu. Họa tiết mới được đóng gói trong file. Cửa tương tác được Unity tạo lúc chạy. Thư mục `Authoring~` và bản build bị Git bỏ qua theo cấu hình dự án.
- Chạy hai lệnh dưới tại thư mục dự án khi muốn tạo lại từ mã nguồn. Lệnh đầu dùng Python với NumPy và Pillow. Lệnh sau đọc FBX và JSON hiện tại rồi ghi lại file Blender và FBX trang trí. Nếu đã sửa tay file Blender, hãy lưu bản chỉnh sửa riêng trước khi sinh lại.
- Trong Unity chọn **Tools → Naruto → Architecture → Refresh six villages** rồi **Tools → Naruto → Vertical Slice - 2. Build Standalone Windows64**. Có thể gọi trực tiếp `NarutoGame.EditorTools.VillageArchitectureBuilder.RefreshAndBuild` khi build bằng dòng lệnh.

```powershell
python Tools/WorldAuthoring/village_atlas.py
& 'D:\Downloads\App\Blender\blender.exe' -b --factory-startup --disable-autoexec --python-exit-code 1 -P Tools/WorldAuthoring/build_village_architecture.py
```

Sau khi Unity nhập lại tài nguyên và build thành công, có thể kiểm tra bằng các lệnh sau.

```powershell
python Tools/WorldAuthoring/check_village_data.py
$game = 'Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe'
$out = (New-Item -ItemType Directory -Force -Path 'Docs/ArchitectureQA/Local').FullName
& $game -batchmode -force-d3d11 -vsmovetest -vscollisiontest -vsworldtest -vsdoortest -vsout $out -logFile "$out/gameplay.log" | Out-Null
& $game -screen-fullscreen 0 -force-d3d11 -vsarchitecture -vsout $out -logFile "$out/views.log" | Out-Null
```
