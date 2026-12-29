# Kết ấn khi dùng E và Q

[Xem chậm 4 lần](Team7_HandSeals.mp4) · [Kết quả kiểm tra Unity](UnityQA.txt)

Video đặt E bên trái và Q bên phải. Camera riêng trong Unity ghi cận cảnh phần lấy đà của từng prefab. Video bỏ qua phần triệu hồi phân thân để dễ thấy ngón tay. Mỗi đoạn dài 64 khung hình, lấy mẫu ở 120 Hz và phát ở 30 fps. Khi chơi, thời điểm ra đòn và chi phí chakra vẫn như cũ.

| Nhân vật | E | Q |
| --- | --- | --- |
| Naruto V2 | [Chụm tay rồi xoay lòng bàn tay để tụ Rasengan](NarutoV2_E.png) | [Bắt chéo hai cặp ngón tay](NarutoV2_Q.png) |
| Sasuke | [Đổi từ thế chéo sang chụm ngón](Sasuke_E.png) | [Giữ một ngón dọc, hai ngón ngang](Sasuke_Q.png) |
| Sakura | [Ép nắm tay vào lòng bàn tay trước khi đấm](Sakura_E.png) | [Chắp tay rồi mở như cánh hoa](Sakura_Q.png) |
| Kakashi | [Chụm rồi bắt chéo ngón trước Raikiri](Kakashi_E.png) | [Đưa hai ngón lên cạnh mắt](Kakashi_Q.png) |
| Naruto Open World | [Rasengan](Naruto_E.png) | [Phân thân](Naruto_Q.png) |

## Chỉnh chuyển động trong Blender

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

Đợi Unity kết thúc trước khi chạy Blender. Bài kiểm tra gọi trực tiếp hai kỹ năng trên từng prefab, đo bước dịch chuyển và góc xoay cổ tay, kiểm tra thời điểm phát chiêu cùng thế chéo ngón của Naruto. Bài này không chạy màn chơi, tính sát thương hay kiểm tra hiệu năng trong giao tranh.
