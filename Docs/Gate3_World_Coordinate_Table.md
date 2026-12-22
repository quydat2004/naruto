# Giai đoạn 3 — Bảng Tọa Độ Unity Thế Giới Mở 4.000 × 4.000 m

> **Quy ước hệ trục bắt buộc (đã kiểm chứng toán học trực tiếp từ GLB `C03_04` và `Suna`):**
> - **Blender (tay phải):** `+X` = Đông, `+Y` = Bắc, `+Z` = Cao (mét).
> - **glTF xuất trung gian (tay phải, Y-up):** `(x_g, y_g, z_g) = (X_b, Z_b, -Y_b)`.
> - **Unity (tay trái, Y-up):**
>   - `X_unity = +X_blender = +x_gltf` (**Đông = +X**, `[-2000 .. +2000]`)
>   - `Y_unity = +Z_blender = +y_gltf` (**Cao = +Y**)
>   - `Z_unity = +Y_blender = -z_gltf` (**Bắc = +Z**, `[-2000 .. +2000]`)
> - Khi đổi tay phải glTF → tay trái Unity bằng phép đảo dấu trục Z (`z -> -z`), mọi tam giác được đảo thứ tự đỉnh `(i0, i1, i2) -> (i0, i2, i1)` và pháp tuyến `(nx, ny, -nz)` để **KHÔNG xoay bù, KHÔNG lật gương Đông–Tây hay Bắc–Nam** và mặt pháp tuyến luôn hướng ra ngoài chuẩn xác.
> - **Ảnh bản đồ 4096×4096 (`Assets/Map/UI/minimap.png`)** khớp 1:1 với tọa độ Unity:
>   - `u = (X_unity + 2000) / 4000` (trái = Tây `-2000`, phải = Đông `+2000`)
>   - `v = (Z_unity + 2000) / 4000` (dưới = Nam `-2000`, trên = Bắc `+2000`)

---

## 1. Bảng Tọa Độ 13 Làng & Địa Danh Chính (Unity World Meters)

| Mã vùng (`regionId`) | Tên tiếng Việt | Loại | Tọa độ Unity `(X, Y, Z)` | Ô Chunk `(cx, cz)` | Khí hậu / Thời tiết | Đặc trưng kiến trúc & mốc nhận biết |
|---|---|---|---:|:---:|---|---|
| `Konoha` | Làng Lá (Konohagakure) | Đại Quốc | `(0, 1.6, 0)` *(Cổng Nam: `0, 1.6, -162`)* | `(8, 8)` | Nắng ấm, lá bay | Trung tâm thế giới, Vách 7 Hokage, cổng nam, học viện, Ichiraku, sân tập, nghĩa trang anh hùng |
| `Suna` | Làng Cát (Sunagakure) | Đại Quốc | `(-1400, 24.0, -850)` | `(2, 4)` | Bão cát / Nắng gắt | Vành hẻm núi canyon, 120 nhà mái vòm đất nung, tòa Kazekage, ốc đảo |
| `Iwa` | Làng Đá (Iwagakure) | Đại Quốc | `(-1250, 149.0, +1100)` | `(3, 12)` | Gió cao nguyên đá | Bậc đá đỏ xếp tầng, 96 nhà đá, khu mỏ, cầu treo, thác cao nguyên |
| `Kumo` | Làng Mây (Kumogakure) | Đại Quốc | `(+1350, 235.0, +1200)` | `(13, 12)` | Biển mây / Sấm nhẹ | Đỉnh núi cột đá cao nhất (+235m), 96 nhà vách đá, tháp thu lôi, cầu dây |
| `Kiri` | Làng Sương Mù (Kirigakure) | Đại Quốc | `(+1500, -6.0, -950)` | `(14, 4)` | Sương mù dày đặc | Quần đảo đông nam, 64 nhà mái cong, tháp trụ Mizukage, cảng & bến tàu |
| `Ame` | Làng Mưa (Amegakure) | Làng Lớn | `(-800, 19.0, +150)` | `(4, 8)` | Mưa rơi liên tục | 92 công trình tháp công nghiệp thép, ống dẫn, cầu sắt, kênh nước |
| `Iron` | Thiết Quốc (Land of Iron) | Quốc Gia | `(-100, 166.0, +1650)` | `(7, 14)` | Tuyết rơi dày | Thành trì samurai mái tuyết ở cực Bắc, rừng thông lạnh, cổng đá |
| `Waves` | Sóng Quốc (Land of Waves) | Làng Nhỏ | `(+950, -6.0, -350)` | `(11, 6)` | Gió biển | Cảng cá, cầu dài Đại Cầu Naruto nối sang Dock & Kiri, điểm phà |
| `Uzushio` | Tàn Tích Uzushio | Di Tích | `(+1050, -6.0, -780)` | `(12, 4)` | Sóng xoáy biển | Cột đá đổ vỡ, mặt nạ gia tộc Uzumaki, dòng xoáy nước ven đảo |
| `Kusa` | Làng Cỏ (Kusagakure) | Làng Nhỏ | `(-690, 57.0, +700)` | `(5, 10)` | Gió đồng cỏ | Cối xay gió, đồng cỏ xanh, cầu đá bắc suối |
| `Taki` | Làng Thác (Takigakure) | Làng Nhỏ | `(-250, 89.0, +1050)` | `(7, 12)` | Hơi nước thác | Thác nước lớn, lối đi ẩn sau màn nước, đại thụ & hồ trong |
| `Yu` | Làng Suối Nóng (Yugakure) | Làng Nhỏ | `(+800, 67.0, +650)` | `(11, 10)` | Hơi nước ấm | Hồ suối nước nóng bốc hơi, rừng tre, nhà trọ cổ truyền |
| `Oto` | Làng Âm Thanh (Otogakure) | Làng Nhỏ | `(+350, 85.0, +900)` | `(9, 11)` | U ám / Sương núi | Cổng đá ngụy trang, căn cứ thí nghiệm ẩn dưới đồi |
| `Valley` | Thung Lũng Tận Cùng | Địa Danh | `(+650, 48.0, +350)` | `(10, 9)` | Hơi thác mạnh | Hai đại tượng Hashirama–Madara đối diện bên thác nước lớn |
| `ForestOfDeath` | Rừng Chết (Training 44) | Địa Danh | `(-210, 8.0, +115)` | `(7, 8)` | Rừng rậm ẩm | Hàng rào lưới thép, cây đại thụ cổ, tháp trung tâm |

---

## 2. Bảng Nút Giao Thông Liên Thông (22 Nút / 27 Cạnh — Tổng 18,3 km)

| Nút đường | Unity `(X, Y, Z)` | Kết nối trực tiếp |
|---|---:|---|
| `Konoha` (Cổng Nam) | `(0, 1.6, -162)` | `Cross` |
| `Cross` | `(0, 3.0, -245)` | `Konoha`, `West`, `East` |
| `West` | `(-485, 13.0, -222)` | `Cross`, `Ford` |
| `Ford` | `(-503, 25.0, +145)` | `West`, `Ame`, `North` |
| `North` | `(-507, 56.0, +600)` | `Ford`, `Kusa`, `Taki` |
| `East` | `(+502, 7.0, -235)` | `Cross`, `Pass`, `Waves`, `Uzushio` |
| `Pass` | `(+510, 32.0, +70)` | `East`, `Valley` |
| `Dock` | `(+1250, -6.0, -350)` | `Waves`, `Kiri` |
| `Cape` | `(+1115, 29.0, +365)` | `Yu`, `Waves` |
| `Valley` | `(+650, 48.0, +350)` | `Pass`, `Oto`, `Yu` |

### Kiểm chứng tuyến liên thông chính (không cần dịch chuyển):
1. **Konoha → Suna** (`~2.613 m`): `Konoha → Cross → West → Ford → Ame → Suna`
2. **Konoha → Kumo** (`~2.785 m`): `Konoha → Cross → East → Pass → Valley → Yu → Kumo`
3. **Konoha → Kiri** (`~2.198 m`): `Konoha → Cross → East → Waves → Dock → Kiri` (và nhánh phụ `East → Uzushio → Kiri`)
4. **Konoha → Iron (Thiết Quốc)** (`~2.915 m`): `Konoha → Cross → West → Ford → North → Taki → Iron`

---

## 3. Quy Hoạch Chia Ô Chunk 250 × 250 m
- Lưới `16 × 16` ô (`C00_00` đến `C15_15`), mỗi ô đúng `250 × 250 m`:
  - `cx = floor((X_unity + 2000) / 250)` (`00..15`, Tây → Đông)
  - `cz = floor((Z_unity + 2000) / 250)` (`00..15`, Nam → Bắc)
  - Kiểm chứng ô `C03_04`: `X ∈ [-1250, -1000]`, `Z ∈ [-1000, -750]` (sát rìa đông Suna).
- Streaming runtime:
  - Terrain + Foliage: tải vùng `5 × 5` ô xung quanh người chơi (tổng bán kính ~625m), tự động hủy mesh ra khỏi VRAM khi rời khỏi phạm vi.
  - Villages (13 làng): tự động chuyển `LOD0` (`< 480m`) → `LOD1` (`480m..1250m`) → Unload (`> 1250m`).
  - Roads, Water, POI Landmarks: stream theo bounding box khoảng cách.
