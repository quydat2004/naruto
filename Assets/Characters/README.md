# Nhân vật Konoha

[Đối chiếu ảnh và model](Preview~/index.html) · [Số liệu kiểm tra](Preview~/verification.json) · [Đội 7 trong Play Mode](Preview~/Team7-Play.png) · [Ảnh Editor](Preview~/Team7.png) · [Scene Đội 7](Shared/Team7.unity)

Mở từ thư mục gốc dự án bằng Unity 2022.3.62f3, chờ nhập FBX và URP 14.0.12 rồi mở scene và bấm Play. Cảnh thử mỗi nhân vật là `Konoha_<tên>.unity` nằm cạnh prefab. Cảnh nhóm dùng Tab để chọn người điều khiển, R để trở về đội hình. Các scene này dùng bản trích hình học phố chính, quán Ichiraku, nhà và tòa Hokage từ map của dự án. Bản trích có collider mặt đường và tường, dùng màu đỉnh giản lược để quan sát tỷ lệ. Không chỉnh project gốc sang URP toàn cục.

## Xem và sửa trong Blender

Các file `Preview~/Blender-*.blend` mở dưới dạng bảng nhân vật 3D. Cảnh dùng liên kết tương đối tới collection LOD0 của từng file gốc. Nhấn Space để xem Idle, F12 để render lại bằng Cycles. Giữ cùng cấu trúc thư mục nếu di chuyển dữ liệu. Tên thư mục có dấu ~ để Unity bỏ qua nguồn Blender.

Khi chỉnh riêng một nhân vật, mở `Tên/Authoring~/Tên.blend` trong Blender 5.2.3. Ảnh màu chính đã đóng gói. Tắt chế độ ẩn Armature trong Outliner và bật Overlays trong 3D Viewport để xem xương. Đổi clip trong Dope Sheet ở chế độ Action Editor. Mở dữ liệu Face_LOD0 để điều chỉnh Shape Keys. LOD1 và LOD2 được ẩn khi mở file. Đổi ảnh PNG trong node Image Texture nếu cần xem các biến thể. Chỉnh trong file nguồn rồi lưu, mở lại file nhóm sẽ thấy nội dung mới. Thay đổi thủ công cần được bảo vệ trước khi chạy lại script tạo hình.

## Chuyển động

| Phím | Hành động |
|---|---|
| WASD · Shift | Đi và chạy |
| Space · Q | Nhảy rồi tiếp đất, dash |
| F · E | Đánh thường, kỹ năng |
| B · C | Xem clip bơi, leo |
| H · N | Bị đánh, ngã |
| 1 đến 4 | Cười, giận, ngạc nhiên, nói |
| Phím mũi tên | Hướng nhìn |
| V | Đổi biến thể nếu có |

## Bàn giao theo đợt

Đã xác minh và chuyển 49/49 prefab.

### Đợt 1 · 8/8

[Mở cả nhóm trong Blender](Preview~/Blender-01.blend) · [Bảng tạo hình](Preview~/Blender-01.png)

| Nhân vật | Cao (m) | LOD0 | LOD1 | LOD2 | Ảnh |
|---|---:|---:|---:|---:|---|
| [Naruto](Naruto/README.md) | 1.640 | 33.690 | 16.519 | 9.079 | [Unity](Naruto/Authoring~/preview/unity.png) |
| [Sasuke](Sasuke/README.md) | 1.650 | 37.776 | 18.700 | 9.162 | [Unity](Sasuke/Authoring~/preview/unity.png) |
| [Sakura](Sakura/README.md) | 1.598 | 33.224 | 15.122 | 7.962 | [Unity](Sakura/Authoring~/preview/unity.png) |
| [Kakashi](Kakashi/README.md) | 1.812 | 38.486 | 18.517 | 10.100 | [Unity](Kakashi/Authoring~/preview/unity.png) |
| [Hinata](Hinata/README.md) | 1.598 | 29.632 | 14.560 | 8.104 | [Unity](Hinata/Authoring~/preview/unity.png) |
| [Shikamaru](Shikamaru/README.md) | 1.650 | 34.286 | 16.885 | 9.446 | [Unity](Shikamaru/Authoring~/preview/unity.png) |
| [Gaara](Gaara/README.md) | 1.655 | 39.636 | 19.042 | 9.462 | [Unity](Gaara/Authoring~/preview/unity.png) |
| [Itachi](Itachi/README.md) | 1.782 | 32.392 | 15.723 | 8.272 | [Unity](Itachi/Authoring~/preview/unity.png) |

### Đợt 2 · 12/12

[Mở cả nhóm trong Blender](Preview~/Blender-02.blend) · [Bảng tạo hình](Preview~/Blender-02.png)

| Nhân vật | Cao (m) | LOD0 | LOD1 | LOD2 | Ảnh |
|---|---:|---:|---:|---:|---|
| [Sai](Sai/README.md) | 1.650 | 25.180 | 12.928 | 7.702 | [Unity](Sai/Authoring~/preview/unity.png) |
| [Yamato](Yamato/README.md) | 1.790 | 25.630 | 13.128 | 7.758 | [Unity](Yamato/Authoring~/preview/unity.png) |
| [Kiba](Kiba/README.md) | 1.644 | 25.174 | 12.584 | 7.388 | [Unity](Kiba/Authoring~/preview/unity.png) |
| [Shino](Shino/README.md) | 1.518 | 25.644 | 12.626 | 7.422 | [Unity](Shino/Authoring~/preview/unity.png) |
| [Kurenai](Kurenai/README.md) | 1.696 | 26.192 | 12.414 | 7.300 | [Unity](Kurenai/Authoring~/preview/unity.png) |
| [Choji](Choji/README.md) | 1.642 | 28.766 | 13.976 | 8.650 | [Unity](Choji/Authoring~/preview/unity.png) |
| [Ino](Ino/README.md) | 1.627 | 22.070 | 10.874 | 6.076 | [Unity](Ino/Authoring~/preview/unity.png) |
| [Asuma](Asuma/README.md) | 1.846 | 28.388 | 14.264 | 8.890 | [Unity](Asuma/Authoring~/preview/unity.png) |
| [Neji](Neji/README.md) | 1.649 | 21.646 | 10.774 | 6.376 | [Unity](Neji/Authoring~/preview/unity.png) |
| [RockLee](RockLee/README.md) | 1.578 | 21.764 | 11.090 | 5.848 | [Unity](RockLee/Authoring~/preview/unity.png) |
| [Tenten](Tenten/README.md) | 1.549 | 24.070 | 12.132 | 7.412 | [Unity](Tenten/Authoring~/preview/unity.png) |
| [MightGuy](MightGuy/README.md) | 1.841 | 25.918 | 13.336 | 7.372 | [Unity](MightGuy/Authoring~/preview/unity.png) |

### Đợt 3 · 14/14

[Mở cả nhóm trong Blender](Preview~/Blender-03.blend) · [Bảng tạo hình](Preview~/Blender-03.png)

| Nhân vật | Cao (m) | LOD0 | LOD1 | LOD2 | Ảnh |
|---|---:|---:|---:|---:|---|
| [Temari](Temari/README.md) | 1.662 | 25.780 | 12.974 | 7.806 | [Unity](Temari/Authoring~/preview/unity.png) |
| [Kankuro](Kankuro/README.md) | 1.754 | 27.116 | 13.698 | 7.788 | [Unity](Kankuro/Authoring~/preview/unity.png) |
| [Jiraiya](Jiraiya/README.md) | 1.849 | 28.154 | 13.586 | 8.118 | [Unity](Jiraiya/Authoring~/preview/unity.png) |
| [Tsunade](Tsunade/README.md) | 1.674 | 27.828 | 13.552 | 7.804 | [Unity](Tsunade/Authoring~/preview/unity.png) |
| [Orochimaru](Orochimaru/README.md) | 1.794 | 27.956 | 12.922 | 7.624 | [Unity](Orochimaru/Authoring~/preview/unity.png) |
| [Hiruzen](Hiruzen/README.md) | 1.651 | 20.930 | 11.130 | 6.796 | [Unity](Hiruzen/Authoring~/preview/unity.png) |
| [Minato](Minato/README.md) | 1.802 | 29.710 | 15.396 | 9.296 | [Unity](Minato/Authoring~/preview/unity.png) |
| [Kushina](Kushina/README.md) | 1.621 | 24.089 | 11.648 | 6.777 | [Unity](Kushina/Authoring~/preview/unity.png) |
| [Hashirama](Hashirama/README.md) | 1.849 | 29.820 | 14.562 | 8.704 | [Unity](Hashirama/Authoring~/preview/unity.png) |
| [Tobirama](Tobirama/README.md) | 1.815 | 29.644 | 14.608 | 9.052 | [Unity](Tobirama/Authoring~/preview/unity.png) |
| [KillerBee](KillerBee/README.md) | 1.845 | 29.348 | 14.022 | 8.722 | [Unity](KillerBee/Authoring~/preview/unity.png) |
| [A](A/README.md) | 1.850 | 25.768 | 13.054 | 7.794 | [Unity](A/Authoring~/preview/unity.png) |
| [Mei](Mei/README.md) | 1.753 | 28.876 | 13.446 | 7.902 | [Unity](Mei/Authoring~/preview/unity.png) |
| [Onoki](Onoki/README.md) | 1.326 | 24.984 | 11.930 | 8.084 | [Unity](Onoki/Authoring~/preview/unity.png) |

### Đợt 4 · 15/15

[Mở cả nhóm trong Blender](Preview~/Blender-04.blend) · [Bảng tạo hình](Preview~/Blender-04.png)

| Nhân vật | Cao (m) | LOD0 | LOD1 | LOD2 | Ảnh |
|---|---:|---:|---:|---:|---|
| [Kisame](Kisame/README.md) | 1.849 | 29.530 | 13.879 | 7.642 | [Unity](Kisame/Authoring~/preview/unity.png) |
| [Deidara](Deidara/README.md) | 1.689 | 23.006 | 10.640 | 6.618 | [Unity](Deidara/Authoring~/preview/unity.png) |
| [Sasori](Sasori/README.md) | 1.642 | 29.336 | 13.717 | 7.542 | [Unity](Sasori/Authoring~/preview/unity.png) |
| [Hidan](Hidan/README.md) | 1.787 | 29.756 | 14.667 | 8.576 | [Unity](Hidan/Authoring~/preview/unity.png) |
| [Kakuzu](Kakuzu/README.md) | 1.849 | 25.013 | 13.360 | 7.967 | [Unity](Kakuzu/Authoring~/preview/unity.png) |
| [Pain](Pain/README.md) | 1.768 | 28.242 | 13.903 | 8.356 | [Unity](Pain/Authoring~/preview/unity.png) |
| [Konan](Konan/README.md) | 1.697 | 25.698 | 12.873 | 7.404 | [Unity](Konan/Authoring~/preview/unity.png) |
| [Obito](Obito/README.md) | 1.812 | 23.736 | 11.796 | 7.106 | [Unity](Obito/Authoring~/preview/unity.png) |
| [Madara](Madara/README.md) | 1.831 | 29.240 | 14.066 | 8.280 | [Unity](Madara/Authoring~/preview/unity.png) |
| [Kabuto](Kabuto/README.md) | 1.761 | 26.956 | 13.528 | 7.889 | [Unity](Kabuto/Authoring~/preview/unity.png) |
| [Iruka](Iruka/README.md) | 1.780 | 25.392 | 12.812 | 7.688 | [Unity](Iruka/Authoring~/preview/unity.png) |
| [Konohamaru](Konohamaru/README.md) | 1.485 | 20.156 | 10.480 | 6.214 | [Unity](Konohamaru/Authoring~/preview/unity.png) |
| [Boruto](Boruto/README.md) | 1.480 | 21.232 | 11.200 | 6.966 | [Unity](Boruto/Authoring~/preview/unity.png) |
| [Sarada](Sarada/README.md) | 1.470 | 20.753 | 10.330 | 6.207 | [Unity](Sarada/Authoring~/preview/unity.png) |
| [Mitsuki](Mitsuki/README.md) | 1.495 | 22.854 | 11.186 | 6.594 | [Unity](Mitsuki/Authoring~/preview/unity.png) |

[Konoha 11 trong Play Mode](Preview~/Konoha11-Play.png) · [Ảnh Editor](Preview~/Konoha11.png) · [Scene nhóm](Shared/Konoha11.unity)

## Dữ liệu dùng chung

- `Shared/LeafActor.cs` quản lý Animator, blendshape, thời gian chớp mắt, đổi vật liệu và hiệu ứng minh họa. `Shared/LeafStage.cs` điều khiển cảnh thử. Trong Play Mode cảnh dùng `Shared/VillageURP.asset` và khôi phục cấu hình trước khi thoát. Để dùng shader đầy đủ trong scene khác, gán asset URP cho scene qua cấu hình pipeline của dự án. Shader có pass xem trước cho Built-in.
- `Shared/InkAndSun.shader` đọc atlas sRGB, ba bậc sáng, viền theo màu vùng, rim, vệt sáng tóc, bóng chính và sương. Mặt nạ màu đỉnh lần lượt tách tóc, da, kim loại và chi tiết mặt. UV có vùng đệm và chủ ý dùng chung các ô màu. Đây là atlas tái sử dụng ô, cần UV khác nếu muốn bake ánh sáng riêng từng mặt.
- Animator Humanoid có controller riêng, cùng sơ đồ 13 clip và xương phụ. LODGroup chuyển theo chiều cao màn hình 36%, 13,3% và cull dưới 2,2%. Prefab có mesh riêng cho khuôn mặt, tóc, trang phục, đồ đeo và vũ khí khi có. Tất cả dùng chung một atlas mỗi chế độ.
- `Authoring~/` giữ file Blender, ảnh, log thử nghiệm và texture chính đã pack trong file. Mở trực tiếp bằng Blender 5.2.3. Rig và LOD thấp ẩn để tránh trùng hình. Bật xương trong Outliner và dùng Action Editor để chọn clip. Dùng F12 để render vật liệu Cycles. Tên có đuôi ~ giữ cho Unity bỏ qua phần nguồn.
- `Studio~/Tools/` giữ mã tạo hình và nét vẽ. Để thêm nhân vật, đăng ký thông số trong `cast.py`, bổ sung hàm tóc và trang phục theo trường `module` (mặc định `stage2.py`, `stage3.py` hoặc `stage4.py` cho nhân vật phụ) và động tác vào `motion.py`. Đăng ký kỹ năng, hình tham chiếu và thứ tự tương ứng. Từ `Studio~` chạy `python Tools/atlas.py Tên` (Python, NumPy, Pillow), rồi `blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P Tools/author.py -- Tên`. Unity được kiểm tra trong `Studio~/Lab` qua `NinjaStudio.Build`, phương thức kiểm tra chỉ dùng tại Lab. `Tools/reopen.py` mở lại model. `Tools/ship.py` kiểm tra báo cáo rồi đồng bộ các tài sản đã xác minh. `python Tools/audit.py` kiểm tra liên kết GUID, file và thông số đã bàn giao.

## Phạm vi kiểm tra

Đối chiếu bằng ảnh, kiểm tra Unity Humanoid, số LOD và số clip. Bài thử nhanh dùng BakeMesh tại bốn thời điểm mỗi clip. Kiểm tra chi tiết trong mục Đối chiếu chuyển động dưới ảnh của từng nhân vật dùng 415 mẫu, tính cả khung đầu và cuối của từng clip. Chỉ những file có đủ hai báo cáo mới hiện bảng này. Play Mode chạy thử 95 bước điều khiển trên phố, chụp chuyển động từ camera trong game. Hình chụp nhanh từ Editor dùng chính dữ liệu biến dạng BakeMesh vì nhiều lần render trong một frame có thể giữ bộ đệm khung hình trước. Ảnh nhóm kèm đuôi `-Play.png` được chụp trong Play Mode sau khi kiểm tra đủ các avatar và ba LOD trên từng thành viên. Unity kiểm thử chạy riêng dưới `Studio~/Lab` để tránh thay scene đang mở trong Editor của dự án chính.

### Đọc báo cáo chuyển động

- `frames.json` đo trực tiếp lưới LOD0 sau biến dạng trong file Blender đã lưu. `unity-frames.json` đo lại mesh qua Animator Humanoid và BakeMesh trên FBX đã nhập. Đơn vị trong hai file là mét. Khung trong Blender bắt đầu từ 1 và tick trong Unity từ 0. Hai mẫu ở cuối clip lặp có thể khác nhau do cách lấy mẫu ở điểm nối.
- `contact.py` hiệu chỉnh độ cao theo phương thẳng đứng cho từng khung có tiếp đất. Lấy điểm thấp nhất của toàn bộ nhân vật, tính cả áo, phụ kiện và vũ khí. Sàn ở vị trí 0 của prefab. Số dương nhỏ giúp bù làm tròn khi nhập FBX. Động tác Climb, Swim, Fall sử dụng tọa độ riêng và được loại khỏi đánh giá xuyên sàn. Bảng này chưa kiểm tra mặt đất dốc hoặc bước lên bậc.
- `clipcheck.py` kiểm tra tính liên tục của các khóa quaternion, `lookdev.py` đo biên độ từng shape key trên cả ba LOD. `frames.py` đo độ dài cạnh so với tư thế nghỉ cho cạnh trên 2 mm. Chỉ số lớn nhất có thể nằm ở một cạnh rất ngắn. Kiểm tra thêm vị trí và độ dài thực trước khi hiệu chỉnh. `sweepcheck.py` kiểm tra phần lưỡi hái của Hidan phía ngoài đoạn tay nắm bằng BVH.
- `refresh.py` phục vụ nâng cấp các file được tạo trước khi có kiểm tra tiếp đất. Các bản sao trước chỉnh được giữ bên trong `Studio~/Backup/`. Để tránh ghi đè các sửa đổi tay, không chạy lại bộ tạo hình trên file đang sửa.

Mỗi người có một ảnh đầu vào. Phần lưng, độ dày quần áo và chi tiết khuất được suy dựng. Phong cách prototype dùng đường nét, gradient và họa tiết tự viết. Vạt áo và tóc dùng skin theo xương, có thể giao nhau ở góc cực đoan. Điều khiển là bài thử tại chỗ cho chuyển động và kỹ năng, chưa gồm hệ thống sát thương, leo địa hình, nước hay kiểm tra mọi tổ hợp hoạt ảnh trên thế giới mở. Chưa đo hiệu năng trên thiết bị đích.
