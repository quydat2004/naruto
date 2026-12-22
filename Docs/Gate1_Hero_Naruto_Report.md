# Báo cáo Giai đoạn 1: Naruto mẫu chuẩn Anime Shippuden (166cm)

- **Ngày hoàn tất**: 2026-12-22
- **Chiều cao thực đo (Rest Pose)**: `1.6600 m` (`min_z = 0.0000 m`, `max_z = 1.6600 m` — chuẩn cuối Shippuden 166 cm)
- **Nguồn Blender**: `Assets/Game/Characters/NarutoHero/Authoring~/Naruto_Hero_166.blend` (dựng bằng script thủ công `Tools/HeroAuthoring/build_hero_naruto.py` + `generate_naruto_textures.py`, không dùng VRoid)
- **FBX & Prefab Unity**: `Assets/Game/Characters/NarutoHero/Naruto_Hero.fbx` · `NarutoHero.prefab` · `NarutoHero.controller` · Scene kiểm chứng: `Assets/Game/Scenes/Gate1_NarutoHeroShowcase.unity`

---

## 1. Thông số kỹ thuật Hero Naruto

| Hạng mục | Chỉ số thực đo (Unity Win64 Build) |
|---|---|
| **LOD0 / LOD1 / LOD2** | `24,388` tris / `16,039` tris / `11,867` tris |
| **Phân bổ LOD0** | `Face_LOD0` 7,064 · `Hair_LOD0` 7,428 · `Outfit_LOD0` 5,848 · `Body_LOD0` 3,152 · `Gear_LOD0` 956 |
| **Material & Draw Calls riêng nhân vật** | **3 materials** (`NarutoHero_Face`, `NarutoHero_Hair`, `NarutoHero_Cloth`) → ~3–5 draw calls Forward |
| **Texture (nén BC7)** | Face BaseColor 2K, Face SDF 512, Face ILM 2K, Hair BaseColor/ILM 1K, Cloth BaseColor/ILM 2K (tổng VRAM texture scene mức Thấp chỉ **29.5 MB**!) |
| **Rig Humanoid** | **65 xương** (đủ 52 xương Unity Humanoid gồm 30 xương ngón tay + xương phụ `HairCrown`, `Left/RightSideHair`, `HeadbandTailL1/L2/R1/R2`, `JacketHem`, `Left/RightHandSocket`, `BackSocket`) |
| **Facial Blendshapes (12)** | `Blink`, `Blink_L`, `Blink_R`, `Smile`, `Angry`, `Surprise`, `Talk`, `Serious`, `LookLeft`, `LookRight`, `LookUp`, `LookDown` |
| **Animation Clips (18)** | `Idle`, `Walk`, `Run`, `Dash`, `Jump`, `Fall`, `Land`, `Climb`, `Swim`, `Combo1`, `Combo2`, `Combo3`, `KunaiThrow`, `Dodge`, `Hit`, `Knockdown`, `Rasengan`, `ShadowClone` |
| **Shader & Ánh sáng** | `Naruto/AnimeCel` (cel 2–3 bậc, **Face Shadow SDF** tự cập nhật hướng đầu qua `NarutoHeroController`, **Smoothed Outline Normals** bake trong Vertex Color RGB, Hair Angel-Ring Sheen, Rim Light, bóng 1 mặt cho khối đặc và chỉ giữ bóng 2 mặt cho tóc) |
| **VFX Chiêu thức** | `Naruto/ChakraVFX` cho **Rasengan** (lõi plasma + vỏ cầu + 6 dải chakra xoáy) & **Phân Thân (Kage Bunshin)** (khói trắng anime + 2 phân thân thật diễn hoạt) + **Kunai** |

---

## 2. Kết quả đo hiệu năng & kiểm chứng thật trong Build Windows64 (1920×1080, Intel UHD)

Build kiểm chứng: `Builds/Gate1_HeroVerify_Dev/Naruto_Gate1_Verify.exe` (`145.6 MB`, `0` warning, `0` lỗi runtime).

| Mức chất lượng | Độ phân giải | Avg FPS | 1% Low FPS | Draw Calls | Batches | Triangles (toàn cảnh) | Texture VRAM | Lỗi Runtime |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| **Thấp (Low)** | 1920×1080 | **58.48** | **20.97** | **25** | **25** | 451,392 | **29.5 MB** | **0** |
| **Trung bình (Medium, MSAA 2x)** | 1920×1080 | **35.08** | **23.75** | **29** | **29** | 614,893 | 158.0 MB | **0** |

---

## 3. Bằng chứng ảnh chụp & Video Animation thật từ Unity Windows64

- **Video Animation MP4 (90 frame thật từ build Unity Windows64 — Idle, Run, Combo 1-2-3, Kunai, Dodge, Rasengan, Shadow Clone)**: [naruto_hero_unity_animations.mp4](Gate1_Evidence/naruto_hero_unity_animations.mp4) (`1.51 MB`)
- **Mức Thấp (Low)**: [Chính diện toàn thân](Gate1_Evidence/Low_front_fullbody.png) · [Góc 3/4](Gate1_Evidence/Low_three_quarter.png) · [Cận mặt](Gate1_Evidence/Low_face_closeup.png)
- **Mức Trung bình (Medium)**: [Chính diện toàn thân](Gate1_Evidence/Medium_front_fullbody.png) · [Góc 3/4](Gate1_Evidence/Medium_three_quarter.png) · [Nghiêng 90° toàn thân](Gate1_Evidence/Medium_profile_side.png) · [Cận mặt SDF & mắt sâu](Gate1_Evidence/Medium_face_closeup.png) · [Cận mặt nghiêng 90°](Gate1_Evidence/Medium_face_profile.png) · [Mặt sau (ấn Uzumaki + dải băng)](Gate1_Evidence/Medium_back.png)
- **VFX Chiêu thức**: [Rasengan](Gate1_Evidence/Medium_rasengan_vfx.png) · [Phân Thân (Kage Bunshin)](Gate1_Evidence/Medium_shadowclone_vfx.png)
