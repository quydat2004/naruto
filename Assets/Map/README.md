# Bản đồ Naruto

## Vách núi bảy đời Hokage · bản 03

File chính hiện dùng bảy phù điêu và sân ngắm trong collection `39_Cliff_Relief`. Mở [ảnh đối chiếu](Authoring~/preview/relief/index.html), [hồ sơ dựng và kiểm tra](Authoring~/reports/RELIEF.md) hoặc [bản sao lưu trước khi sửa vách](Authoring~/backup/konoha-before-relief.blend). Mã dựng lại nằm trong `Authoring~/scripts/relief/`. File dựng riêng là `Authoring~/build/konoha-relief.blend`. Các ảnh và số liệu bản 02 bên dưới có trước lần chỉnh vách.

Mở [konoha.blend](konoha.blend) để chỉnh thế giới trong Blender. Unity dùng chính file này. Giữ `konoha.blend.meta` đi cùng để bảo toàn GUID.

| Vị trí | Nội dung |
|---|---|
| [Data](Data/) | [Điểm gameplay](Data/poi.json) và [mạng đường](Data/routes.json) |
| [UI](UI/) | [Minimap 4096 × 4096](UI/minimap.png) |
| [Authoring~](Authoring~/README.md) | Bộ dựng Blender, bản sao lưu và tài liệu kỹ thuật |

## Cảnh quan bán chân thực, bản 02

- [So sánh trước và sau ở năm góc máy](Authoring~/preview/surface/index.html)
- [Hướng dẫn vật liệu, LOD, kiểm tra và hiệu năng](Authoring~/reports/SURFACE.md)
- [Bản sao lưu thế giới trước khi nâng cấp](Authoring~/backup/konoha-before-surface.blend)

Dùng Cycles Rendered hoặc F12 để xem đúng thẻ lá và vật liệu. Bản dựng lại nằm trong `Authoring~/build/naruto-surface.blend`. Dùng `Authoring~/rebuild-surface.ps1` cho bản 02. Thư viện GLB và minh họa dưới đây thuộc bản 01.

## Quy hoạch và dữ liệu bản 01

- [Xem các làng và đường đi](Authoring~/preview/index.html)
- [Xem quy hoạch và kết quả kiểm tra](Authoring~/reports/PLAN.md)
- [Mở thư mục các mảnh GLB](Authoring~/exports/)
- [Lấy bản gốc làng Lá trước khi mở rộng](Authoring~/backup/konoha.blend)

## Quy ước lưu

Đặt dữ liệu dùng trong game tại `Data/`, hình giao diện tại `UI/`. Giữ các bản thử, file trung gian, ảnh kiểm tra và công cụ dựng trong `Authoring~/`. Dấu `~` ở cuối tên thư mục giúp Unity bỏ qua bộ dựng. Dùng File Explorer để xem thư mục này.

Lệnh dựng lại trong `Authoring~/rebuild.ps1` ghi bản mới vào `Authoring~/build/`. Các chỉnh sửa tay trong file chính và dữ liệu đang dùng không bị ghi đè. Khi phát hành bản dựng mới, đối chiếu nội dung trước khi cập nhật file chính, `Data/` và `UI/`. Không chép đè các file `.meta`.
