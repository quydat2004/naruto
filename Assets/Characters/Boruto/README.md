# Boruto

Đợt 4  ·  1.480 m tính cả tóc và phụ kiện đội đầu  ·  1024 px

[So sánh trực tiếp](../Preview~/index.html#Boruto) · [Ảnh tham chiếu](../47-boruto-uzumaki.jpg) · [Mở model Blender](Authoring~/Boruto.blend) · [FBX](Boruto.fbx) · [Prefab](Boruto.prefab) · [Cảnh thử](Konoha_Boruto.unity)

Tóc vàng tán rộng với sợi ahoge dựng giữa đỉnh, mắt lam, hai vạch mỗi má và băng trán đen Làng Lá có dải đuôi. Áo khoác đen mở khóa lót cổ hồng tím và sọc tay áo, áo phông trắng, dây chuyền bu-lông và bốt hở ngón cao cổ.

Bao kunai bên đùi phải và dây chuyền bu-lông trước ngực. Thế gom Vanishing Rasengan bằng hai bàn tay trước ngực theo ảnh 47.

## Trình bày

[Trước](Authoring~/preview/front.png) · [Góc ba phần tư](Authoring~/preview/three-quarter.png) · [Nghiêng](Authoring~/preview/profile.png) · [Sau](Authoring~/preview/back.png) · [Cận mặt](Authoring~/preview/face.png) · [Tư thế](Authoring~/preview/signature.png)

[Unity URP](Authoring~/preview/unity.png) · [Phố Konoha](Authoring~/preview/unity-scale.png) · [Ngã](Authoring~/preview/prone.png) · [Chạy](Authoring~/preview/play-run.png) · [Trên không](Authoring~/preview/play-fall.png) · [Dash](Authoring~/preview/play-dash.png) · [Kỹ năng](Authoring~/preview/play-special.png)

[12 động tác](Authoring~/preview/poses.png) · [Biểu cảm và hướng nhìn](Authoring~/preview/expressions.png) · [Đối chiếu LOD](Authoring~/preview/lods.png)



## Cấu hình

| LOD | Tam giác | Tỷ lệ | Mesh |
|---|---:|---:|---:|
| 0 | 21.232 | 100.0% | 6 |
| 1 | 11.200 | 52.8% | 6 |
| 2 | 6.966 | 32.8% | 6 |

Rig có 63 xương, Unity ánh xạ 52 xương Humanoid gồm 30 xương ngón tay. Mỗi đỉnh có tối đa 3 ảnh hưởng. Điểm gắn gồm LeftHandSocket, RightHandSocket và BackSocket.

Biểu cảm và mắt dùng Smile, Angry, Surprise, Blink, Talk, LookLeft, LookRight, LookUp, LookDown. Bộ vật liệu gồm Color. UV dùng chung các ô atlas giữa vùng cùng loại. Họa tiết được tạo bằng mã và nét vẽ vector. Không dán ảnh mẫu lên model.

Animator dùng Attack, Climb, Dash, Fall, Hit, Idle, Jump, Knockdown, Land, Run, Special, Swim, Walk. Special là Vanishing Rasengan. Bấm Play trong cảnh thử. Xem phím điều khiển trong [hướng dẫn chung](../README.md).

## Kết quả

Blender đã mở lại file, kiểm tra UV trong miền 0–1, trọng số, số tam giác và ảnh đóng gói. Unity 2022.3.62f3 dùng Direct3D11 với Intel(R) UHD Graphics. Đã lấy mẫu nhanh ở bốn thời điểm mỗi clip và chạy 95 bước điều khiển trong Play Mode. Đã đo lại 415 mẫu trong Blender và 415 mẫu qua Animator cùng BakeMesh trong Unity. Điểm thấp nhất ở các clip có mặt sàn trong Unity là 2.10 mm so với gốc prefab.

[Kiểm tra Blender](Authoring~/reopen.json) · [Đo biến dạng](Authoring~/validation.json) · [Báo cáo Unity](Authoring~/unity.json) · [Nhật ký Play Mode](Authoring~/play.txt)

[Các khung đã render](Authoring~/poses.json) · [Kiểm tra xuyên thân](Authoring~/fit.json) · [Độ liên tục của xương](Authoring~/rotations.json) · [Độ dịch chuyển các nét mặt](Authoring~/lookdev.json) · [Căn tiếp đất](Authoring~/contact.json) · [Khung hình Blender](Authoring~/frames.json) · [Khung hình Unity](Authoring~/unity-frames.json)

Đòn đặc trưng mới có chuyển động tụ cầu ở hai tay, chưa kèm khối hiệu ứng cầu năng lượng hay ném cầu. Cần kiểm thêm khi phối clip khác, đổi vũ khí hoặc dùng địa hình dốc. Các hiệu ứng minh họa chưa có hệ thống sát thương.
