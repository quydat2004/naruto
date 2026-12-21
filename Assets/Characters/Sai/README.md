# Sai

Đợt 2  ·  1.650 m tính cả tóc và phụ kiện đội đầu  ·  1024 px

[So sánh trực tiếp](../Preview~/index.html#Sai) · [Ảnh tham chiếu](../05-sai.jpg) · [Mở model Blender](Authoring~/Sai.blend) · [FBX](Sai.fbx) · [Prefab](Sai.prefab) · [Cảnh thử](Konoha_Sai.unity)

Tóc đen ngắn, mái lệch, làn da nhạt, nụ cười khép và áo giáp xanh ô liu theo mẫu chiến tranh.

Tay phải cầm cọ, tay trái cầm cuộn giấy, đoản kiếm sau vai. Động tác Special phẩy cọ.

## Trình bày

[Trước](Authoring~/preview/front.png) · [Góc ba phần tư](Authoring~/preview/three-quarter.png) · [Nghiêng](Authoring~/preview/profile.png) · [Sau](Authoring~/preview/back.png) · [Cận mặt](Authoring~/preview/face.png) · [Tư thế](Authoring~/preview/signature.png)

[Unity URP](Authoring~/preview/unity.png) · [Phố Konoha](Authoring~/preview/unity-scale.png) · [Ngã](Authoring~/preview/prone.png) · [Chạy](Authoring~/preview/play-run.png) · [Trên không](Authoring~/preview/play-fall.png) · [Dash](Authoring~/preview/play-dash.png) · [Kỹ năng](Authoring~/preview/play-special.png)

[Biểu cảm và hướng nhìn](Authoring~/preview/expressions.png) · [Đối chiếu LOD](Authoring~/preview/lods.png)



## Cấu hình

| LOD | Tam giác | Tỷ lệ | Mesh |
|---|---:|---:|---:|
| 0 | 25.180 | 100.0% | 10 |
| 1 | 12.928 | 51.3% | 10 |
| 2 | 7.702 | 30.6% | 10 |

Rig có 63 xương, Unity ánh xạ 52 xương Humanoid gồm 30 xương ngón tay. Mỗi đỉnh có tối đa 3 ảnh hưởng. Điểm gắn gồm LeftHandSocket, RightHandSocket và BackSocket.

Biểu cảm và mắt dùng Smile, Angry, Surprise, Blink, Talk, LookLeft, LookRight, LookUp, LookDown. Bộ vật liệu gồm Color. UV dùng chung các ô atlas giữa vùng cùng loại. Họa tiết được tạo bằng mã và nét vẽ vector. Không dán ảnh mẫu lên model.

Animator dùng Attack, Climb, Dash, Fall, Hit, Idle, Jump, Knockdown, Land, Run, Special, Swim, Walk. Special là Ink stroke. Bấm Play trong cảnh thử. Xem phím điều khiển trong [hướng dẫn chung](../README.md).

## Kết quả

Blender đã mở lại file, kiểm tra UV trong miền 0–1, trọng số, số tam giác và ảnh đóng gói. Unity 2022.3.62f3 dùng Direct3D11 với Intel(R) UHD Graphics. Đã lấy mẫu nhanh ở bốn thời điểm mỗi clip và chạy 95 bước điều khiển trong Play Mode. Đã đo lại 415 mẫu trong Blender và 415 mẫu qua Animator cùng BakeMesh trong Unity. Điểm thấp nhất ở các clip có mặt sàn trong Unity là 2.13 mm so với gốc prefab.

[Kiểm tra Blender](Authoring~/reopen.json) · [Đo biến dạng](Authoring~/validation.json) · [Báo cáo Unity](Authoring~/unity.json) · [Nhật ký Play Mode](Authoring~/play.txt)

[Độ liên tục của xương](Authoring~/rotations.json) · [Độ dịch chuyển các nét mặt](Authoring~/lookdev.json) · [Căn tiếp đất](Authoring~/contact.json) · [Khung hình Blender](Authoring~/frames.json) · [Khung hình Unity](Authoring~/unity-frames.json)

Cuộn giấy ở trạng thái cuốn. Chưa có mực hoặc sinh vật triệu hồi. Cần kiểm thêm khi phối clip khác, đổi vũ khí hoặc dùng địa hình dốc. Các hiệu ứng minh họa chưa có hệ thống sát thương.
