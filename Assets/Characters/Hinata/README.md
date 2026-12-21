# Hinata

Đợt 1  ·  1.598 m tính cả tóc và phụ kiện đội đầu  ·  2048 px

[So sánh trực tiếp](../Preview~/index.html#Hinata) · [Ảnh tham chiếu](../07-hinata-hyuga.jpg) · [Mở model Blender](Authoring~/Hinata.blend) · [FBX](Hinata.fbx) · [Prefab](Hinata.prefab) · [Cảnh thử](Konoha_Hinata.unity)

Mái ngang chia lọn, tóc dài trượt trên mũ áo, tròng mắt nhạt, cổ áo có tấm kim loại và lót lưới.

Kunai, túi đùi, Byakugan và Song Sư Quyền.

## Trình bày

[Trước](Authoring~/preview/front.png) · [Góc ba phần tư](Authoring~/preview/three-quarter.png) · [Nghiêng](Authoring~/preview/profile.png) · [Sau](Authoring~/preview/back.png) · [Cận mặt](Authoring~/preview/face.png) · [Tư thế](Authoring~/preview/signature.png)

[Unity URP](Authoring~/preview/unity.png) · [Phố Konoha](Authoring~/preview/unity-scale.png) · [Ngã](Authoring~/preview/prone.png) · [Chạy](Authoring~/preview/play-run.png) · [Trên không](Authoring~/preview/play-fall.png) · [Dash](Authoring~/preview/play-dash.png) · [Kỹ năng](Authoring~/preview/play-special.png)

[Biểu cảm và hướng nhìn](Authoring~/preview/expressions.png) · [Đối chiếu LOD](Authoring~/preview/lods.png)

[Mặc định](Authoring~/preview/unity-look-0.png) · [Byakugan](Authoring~/preview/unity-look-1.png)

## Cấu hình

| LOD | Tam giác | Tỷ lệ | Mesh |
|---|---:|---:|---:|
| 0 | 29.632 | 100.0% | 6 |
| 1 | 14.560 | 49.1% | 6 |
| 2 | 8.104 | 27.3% | 6 |

Rig có 63 xương, Unity ánh xạ 52 xương Humanoid gồm 30 xương ngón tay. Mỗi đỉnh có tối đa 3 ảnh hưởng. Điểm gắn gồm LeftHandSocket, RightHandSocket và BackSocket.

Biểu cảm và mắt dùng Smile, Angry, Surprise, Blink, Talk, LookLeft, LookRight, LookUp, LookDown. Bộ vật liệu gồm Color, Byakugan. UV dùng chung các ô atlas giữa vùng cùng loại. Họa tiết được tạo bằng mã và nét vẽ vector. Không dán ảnh mẫu lên model.

Animator dùng Attack, Climb, Dash, Fall, Hit, Idle, Jump, Knockdown, Land, Run, Special, Swim, Walk. Special là Twin Lion Fists. Bấm Play trong cảnh thử. Xem phím điều khiển trong [hướng dẫn chung](../README.md).

## Kết quả

Blender đã mở lại file, kiểm tra UV trong miền 0–1, trọng số, số tam giác và ảnh đóng gói. Unity 2022.3.62f3 dùng Direct3D11 với Intel(R) UHD Graphics. Đã lấy mẫu nhanh ở bốn thời điểm mỗi clip và chạy 95 bước điều khiển trong Play Mode. Đã đo lại 415 mẫu trong Blender và 415 mẫu qua Animator cùng BakeMesh trong Unity. Điểm thấp nhất ở các clip có mặt sàn trong Unity là 2.13 mm so với gốc prefab.

[Kiểm tra Blender](Authoring~/reopen.json) · [Đo biến dạng](Authoring~/validation.json) · [Báo cáo Unity](Authoring~/unity.json) · [Nhật ký Play Mode](Authoring~/play.txt)

[Độ liên tục của xương](Authoring~/rotations.json) · [Độ dịch chuyển các nét mặt](Authoring~/lookdev.json) · [Căn tiếp đất](Authoring~/contact.json) · [Khung hình Blender](Authoring~/frames.json) · [Khung hình Unity](Authoring~/unity-frames.json)

Hai vòng sáng đi theo từng bàn tay. Một phần đường vân Byakugan bị tóc mai che. Cần kiểm thêm khi phối clip khác, đổi vũ khí hoặc dùng địa hình dốc. Các hiệu ứng minh họa chưa có hệ thống sát thương.
