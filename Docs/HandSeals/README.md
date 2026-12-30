# Kết ấn khi dùng E và Q

[Xem ở tốc độ chơi](Casts.mp4) · [Xem chậm 4 lần](Team7_HandSeals.mp4) · [Kiểm tra Unity](UnityQA.txt) · [Kiểm tra Windows](Win64.txt)

Video đặt E bên trái và Q bên phải. Mỗi đoạn gồm 96 khung hình Unity lấy mẫu ở 120 Hz, phát ở 30 hình/giây. Camera quay riêng từng mẫu nhân vật để thấy rõ các ngón tay. Bản Windows sáu làng cho điều khiển Naruto V2. Cảnh OpenWorld dùng đủ bốn thành viên Đội 7 trong chế độ kiểm thử nhóm.

Nhấn một lần để tự kết ấn. Khung bên trái màn hình lấy hình trực tiếp từ nhân vật. Nhịp mở đầu kéo dài thêm 16 khung hình ở 60 Hz, khoảng 0,27 giây. E tiêu 40 chakra và hồi sau 5,5 giây. Q tiêu 85 chakra và hồi sau 14 giây. Đòn đánh, hồi máu và phân thân chỉ có tác dụng khi nhân vật hoàn tất động tác. Nếu bị ngắt trước đó, chakra và thời gian hồi đã tính vẫn giữ nguyên.

| Nhân vật | E phát chiêu sau | Q phát chiêu sau |
| --- | --- | --- |
| Naruto, Sasuke, Kakashi | 0,75 giây | 0,51 giây |
| Sakura | 0,43 giây | 0,49 giây |

Hai bàn tay đổi thế trước ngực rồi mới chuyển sang động tác riêng của mỗi chiêu. [Đối thủ ở đấu trường](RivalSeal.png) cũng kết ấn trong 0,85 giây hiện vòng cảnh báo đỏ trước đòn diện rộng. [Kiểm tra giao đấu](Duel.txt) đo độ gần và góc bắt chéo của hai ngón trỏ.

| Nhân vật | E | Q |
| --- | --- | --- |
| Naruto V2 | [Bắt chéo ngón, chụm tay rồi xoay lòng bàn tay tụ Rasengan](NarutoV2_E.png) | [Chụm rồi bắt chéo hai cặp ngón tay](NarutoV2_Q.png) |
| Sasuke | [Dựng ngón, bắt chéo rồi chụm tay](Sasuke_E.png) | [Từ thế chéo chuyển sang một ngón dọc, hai ngón ngang](Sasuke_Q.png) |
| Sakura | [Chắp tay rồi ép nắm tay vào lòng bàn tay trước khi đấm](Sakura_E.png) | [Ép nắm tay, chắp tay rồi mở như cánh hoa](Sakura_Q.png) |
| Kakashi | [Bắt chéo, chụm rồi đổi lại thế chéo trước Raikiri](Kakashi_E.png) | [Đổi từ thế chéo sang chụm rồi đưa hai ngón lên cạnh mắt](Kakashi_Q.png) |
| Naruto Open World | [Rasengan](Naruto_E.png) | [Phân thân](Naruto_Q.png) |

## Chỉnh chuyển động trong Blender

`HandSealMotion.LoadBank` ghép thế mở đầu từ các khung hình của chính nhân vật đó. Khi đổi vị trí các thế trong `bake_hand_seals.py`, cập nhật các chỉ số khung hình tương ứng trong `LoadBank`.

Mỗi model có một bản `HandSeals.blend` trong thư mục `Authoring~` cạnh FBX. Với Naruto V2, mở `Assets/Game/VerticalSlice/NarutoV2/Authoring~/HandSeals.blend`. Bốn model còn lại nằm trong `Assets/Game/Characters/<Tên>Hero/Authoring~/`. Thư mục này được Git bỏ qua theo cấu hình của dự án.

E bắt đầu ở khung 1 và Q ở khung 31. Bật lại Armature trong Outliner và bật Overlays để chỉnh xương. Đường cong `seal_weight` trên Armature điều khiển mức hòa trộn với hoạt ảnh cũ. Unity lấy mẫu ở 60 Hz và nội suy giữa các khung hình. Chỉ chỉnh các xương từ cánh tay đến ngón tay trong khoảng đã đánh dấu.

Sau khi lưu, chạy lệnh sau từ thư mục dự án để xuất lại `Assets/Game/Resources/HandSeals.bytes` từ năm bản đã chỉnh.

```powershell
blender -b --factory-startup --disable-autoexec -P Tools/HeroAuthoring/bake_hand_seals.py -- --from-blend
```

Bỏ `-- --from-blend` khi cần dựng lại toàn bộ từ model nguồn. Chế độ này ghi đè năm bản `HandSeals.blend`.

## Kiểm tra

Đóng Unity Editor của dự án trước khi chạy bằng dòng lệnh. Có thể thay tên chương trình bằng đường dẫn tới Unity 2022.3.62f3 và Blender 5.2.

```powershell
Unity -batchmode -force-d3d11 -projectPath "$PWD" -executeMethod NarutoGame.Benchmark.HandSealAudit.Run -sealqa -sealvideo -logFile "$PWD/Logs/HandSealQA.log"
blender -b --factory-startup --disable-autoexec -P Tools/HeroAuthoring/preview_hand_seals.py
```

Đợi Unity kết thúc trước khi chạy Blender. Bài kiểm tra gọi hai kỹ năng trên từng prefab, đo thời gian giữ ấn, bước dịch chuyển và góc xoay cổ tay, kiểm tra thời điểm phát chiêu cùng thế chéo ngón của Naruto. Khi Sakura tự hồi máu cho đồng đội, bài kiểm tra xác nhận HP vẫn là 400 trong lúc kết ấn và tăng lên 640 khi phát chiêu.

Chạy `.\Tools\BuildAndTest.ps1 -SkillVideo -CombatQA` để kiểm tra trong bản Windows. Ảnh `Naruto_E_Seal_6.png` và `Naruto_Q_Seal_12.png` trong `Logs/Release_*` cho thấy khung cận tay. Bài kiểm tra còn thử ngắt chiêu bằng đòn đánh, kiểm tra việc triệu hồi phân thân và đo số khung hình đối thủ kết ấn trước khi gây sát thương diện rộng.
