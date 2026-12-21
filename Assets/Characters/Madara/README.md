# Madara

Đợt 4  ·  1.831 m tính cả tóc và phụ kiện đội đầu  ·  1024 px

[So sánh trực tiếp](../Preview~/index.html#Madara) · [Ảnh tham chiếu](../39-madara-uchiha.jpg) · [Mở model Blender](Authoring~/Madara.blend) · [FBX](Madara.fbx) · [Prefab](Madara.prefab) · [Cảnh thử](Konoha_Madara.unity)

Mái đen che mắt phải, các lọn tóc dài so le, đường rạn bên mắt trái và giáp đỏ ghép tấm với dây nối tối trên áo tím than. Tư thế khoanh tay theo ảnh số 39.

Giáp vai, đùi và tấm chắn trước. Bốn xương dọc bộ tóc dài. Đổi giữa Sharingan, Mangekyo và Rinnegan bằng V.

## Trình bày

[Trước](Authoring~/preview/front.png) · [Góc ba phần tư](Authoring~/preview/three-quarter.png) · [Nghiêng](Authoring~/preview/profile.png) · [Sau](Authoring~/preview/back.png) · [Cận mặt](Authoring~/preview/face.png) · [Tư thế](Authoring~/preview/signature.png)

[Unity URP](Authoring~/preview/unity.png) · [Phố Konoha](Authoring~/preview/unity-scale.png) · [Ngã](Authoring~/preview/prone.png) · [Chạy](Authoring~/preview/play-run.png) · [Trên không](Authoring~/preview/play-fall.png) · [Dash](Authoring~/preview/play-dash.png) · [Kỹ năng](Authoring~/preview/play-special.png)

[12 động tác](Authoring~/preview/poses.png) · [Biểu cảm và hướng nhìn](Authoring~/preview/expressions.png) · [Đối chiếu LOD](Authoring~/preview/lods.png)

[Mặc định](Authoring~/preview/unity-look-0.png) · [Mangekyo](Authoring~/preview/unity-look-1.png) · [Rinnegan](Authoring~/preview/unity-look-2.png)

## Cấu hình

| LOD | Tam giác | Tỷ lệ | Mesh |
|---|---:|---:|---:|
| 0 | 29.240 | 100.0% | 10 |
| 1 | 14.066 | 48.1% | 10 |
| 2 | 8.280 | 28.3% | 10 |

Rig có 70 xương, Unity ánh xạ 52 xương Humanoid gồm 30 xương ngón tay. Mỗi đỉnh có tối đa 4 ảnh hưởng. Điểm gắn gồm LeftHandSocket, RightHandSocket và BackSocket.

Biểu cảm và mắt dùng Smile, Angry, Surprise, Blink, Talk, LookLeft, LookRight, LookUp, LookDown. Bộ vật liệu gồm Color, Mangekyo, Rinnegan. UV dùng chung các ô atlas giữa vùng cùng loại. Họa tiết được tạo bằng mã và nét vẽ vector. Không dán ảnh mẫu lên model.

Animator dùng Attack, Climb, Dash, Fall, Hit, Idle, Jump, Knockdown, Land, Run, Special, Swim, Walk. Special là Flame wall. Bấm Play trong cảnh thử. Xem phím điều khiển trong [hướng dẫn chung](../README.md).

## Kết quả

Blender đã mở lại file, kiểm tra UV trong miền 0–1, trọng số, số tam giác và ảnh đóng gói. Unity 2022.3.62f3 dùng Direct3D11 với Intel(R) UHD Graphics. Đã lấy mẫu nhanh ở bốn thời điểm mỗi clip và chạy 95 bước điều khiển trong Play Mode. Đã đo lại 415 mẫu trong Blender và 415 mẫu qua Animator cùng BakeMesh trong Unity. Điểm thấp nhất ở các clip có mặt sàn trong Unity là 2.16 mm so với gốc prefab.

[Kiểm tra Blender](Authoring~/reopen.json) · [Đo biến dạng](Authoring~/validation.json) · [Báo cáo Unity](Authoring~/unity.json) · [Nhật ký Play Mode](Authoring~/play.txt)

[Các khung đã render](Authoring~/poses.json) · [Kiểm tra xuyên thân](Authoring~/fit.json) · [Độ liên tục của xương](Authoring~/rotations.json) · [Độ dịch chuyển các nét mặt](Authoring~/lookdev.json) · [Căn tiếp đất](Authoring~/contact.json) · [Khung hình Blender](Authoring~/frames.json) · [Khung hình Unity](Authoring~/unity-frames.json)

Theo ảnh không cầm quạt. Đòn đặc trưng có động tác thi triển, chưa có hiệu ứng lửa. Vạt áo và tóc chuyển động theo xương, cần kiểm thêm khi phối với clip bên ngoài. Cần kiểm thêm khi phối clip khác, đổi vũ khí hoặc dùng địa hình dốc. Các hiệu ứng minh họa chưa có hệ thống sát thương.
