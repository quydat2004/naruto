# Konan

Đợt 4  ·  1.697 m tính cả tóc và phụ kiện đội đầu  ·  1024 px

[So sánh trực tiếp](../Preview~/index.html#Konan) · [Ảnh tham chiếu](../37-konan.jpg) · [Mở model Blender](Authoring~/Konan.blend) · [FBX](Konan.fbx) · [Prefab](Konan.prefab) · [Cảnh thử](Konoha_Konan.unity)

Tóc xanh tím rẽ lệch kèm búi cao, hoa giấy xếp nếp ba lớp, mắt hổ phách có viền tím và khuyên dưới môi. Áo dài thu eo, bốt hở ngón có gót.

Nhẫn ở ngón giữa trái và tám mảnh giấy gấp. Xương RibbonBonePaper00–07 tách từng mảnh khỏi bàn tay khi tung chiêu rồi thu về.

## Trình bày

[Trước](Authoring~/preview/front.png) · [Góc ba phần tư](Authoring~/preview/three-quarter.png) · [Nghiêng](Authoring~/preview/profile.png) · [Sau](Authoring~/preview/back.png) · [Cận mặt](Authoring~/preview/face.png) · [Tư thế](Authoring~/preview/signature.png)

[Unity URP](Authoring~/preview/unity.png) · [Phố Konoha](Authoring~/preview/unity-scale.png) · [Ngã](Authoring~/preview/prone.png) · [Chạy](Authoring~/preview/play-run.png) · [Trên không](Authoring~/preview/play-fall.png) · [Dash](Authoring~/preview/play-dash.png) · [Kỹ năng](Authoring~/preview/play-special.png)

[Cận tay](Authoring~/preview/hands.png) · [Biểu cảm và hướng nhìn](Authoring~/preview/expressions.png) · [Đối chiếu LOD](Authoring~/preview/lods.png)



## Cấu hình

| LOD | Tam giác | Tỷ lệ | Mesh |
|---|---:|---:|---:|
| 0 | 25.698 | 100.0% | 9 |
| 1 | 12.873 | 50.1% | 9 |
| 2 | 7.404 | 28.8% | 9 |

Rig có 71 xương, Unity ánh xạ 52 xương Humanoid gồm 30 xương ngón tay. Mỗi đỉnh có tối đa 4 ảnh hưởng. Điểm gắn gồm LeftHandSocket, RightHandSocket và BackSocket.

Biểu cảm và mắt dùng Smile, Angry, Surprise, Blink, Talk, LookLeft, LookRight, LookUp, LookDown. Bộ vật liệu gồm Color. UV dùng chung các ô atlas giữa vùng cùng loại. Họa tiết được tạo bằng mã và nét vẽ vector. Không dán ảnh mẫu lên model.

Animator dùng Attack, Climb, Dash, Fall, Hit, Idle, Jump, Knockdown, Land, Run, Special, Swim, Walk. Special là Paper rain. Bấm Play trong cảnh thử. Xem phím điều khiển trong [hướng dẫn chung](../README.md).

## Kết quả

Blender đã mở lại file, kiểm tra UV trong miền 0–1, trọng số, số tam giác và ảnh đóng gói. Unity 2022.3.62f3 dùng Direct3D11 với Intel(R) UHD Graphics. Đã lấy mẫu nhanh ở bốn thời điểm mỗi clip và chạy 95 bước điều khiển trong Play Mode. Đã đo lại 415 mẫu trong Blender và 415 mẫu qua Animator cùng BakeMesh trong Unity. Điểm thấp nhất ở các clip có mặt sàn trong Unity là 1.65 mm so với gốc prefab.

[Kiểm tra Blender](Authoring~/reopen.json) · [Đo biến dạng](Authoring~/validation.json) · [Báo cáo Unity](Authoring~/unity.json) · [Nhật ký Play Mode](Authoring~/play.txt)

[Độ liên tục của xương](Authoring~/rotations.json) · [Độ dịch chuyển các nét mặt](Authoring~/lookdev.json) · [Căn tiếp đất](Authoring~/contact.json) · [Khung hình Blender](Authoring~/frames.json) · [Khung hình Unity](Authoring~/unity-frames.json)

Chuyển động giấy được đặt khóa theo xương. Không có mô phỏng gió hoặc biến hình toàn thân. Cần kiểm thêm khi phối clip khác, đổi vũ khí hoặc dùng địa hình dốc. Các hiệu ứng minh họa chưa có hệ thống sát thương.
