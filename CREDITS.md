# CREDITS & ASSET LICENSES — CRYSTAL DEPTHS (HẦM NGỤC PHA LÊ)
<!-- Cập nhật: 2026-12-06 | Nhóm: Nguyễn Đình Huy (TV1) & Nguyễn Công Huy (TV2) | Học phần: MI4090 (K69) -->

Toàn bộ tài nguyên đồ họa, âm thanh và phông chữ trong dự án **Crystal Depths** tuân thủ nghiêm ngặt quy định bản quyền học thuật (100% **CC0 Public Domain**, **SIL Open Font License 1.1**, hoặc tài sản sinh trực tiếp qua API có bản quyền sử dụng phi thương mại/học thuật).

---

## 1. ĐỒ HỌA NHÂN VẬT, QUÁI VẬT & GIAO DIỆN (2D PIXEL ART)
| Bộ tài sản | Nguồn / Tác giả | Giấy phép | Phạm vi sử dụng trong dự án |
|---|---|---|---|
| **Voxel Dungeon Pack Full** (chuẩn hóa 2x2) | Cole Foster | **CC0 (Public Domain)** | Bộ khung nhân vật 2x2 đồng nhất style (`Hero Knight`, 7 loài quái `slime_blue`, `goblin`, `skeleton`, `mage_frost`, `orc`, `golem_magma`, `mimic`, Boss `dark_knight_boss` đủ 4 hướng × 5–6 hành động) |
| **PixelLab AI Map Kit & Objects** | PixelLab MCP API (`create_topdown_tileset`, `create_map_object`, `create_character`, `animate_character`) | Generated via PixelLab API (dự án học tập MI4090) | 5 Wang Tilesets 3 Biome (`crypt_crystal_wall`, `crypt_crystal_moss`, `crypt_crystal_water`, `magma_forge_wall`, `royal_sanctum_wall`), 12 Map Objects (`stairs_down_crystal`, `gate_boss_portal`, `prop_*`), **NPC Merchant 4 hướng + animation thở**, 6 Loot Icons (`32x32`), 2 Combat VFX (`48x48`) |
| **UI Pixel-Art Backgrounds** | Antigravity `image-generator` | Generated for MI4090 academic project | 3 ảnh nền màn hình đồng nhất style (`main_menu_bg.png`, `victory_bg.png`, `gameover_bg.png`) |
| **Raven Fantasy Icons (`32x32`)** | Raven / Clockwork Raven | **CC0 / Free Commercial Use** | Tài nguyên tham chiếu biểu tượng trang bị trong `assets_src/raven-fantasy-icons/` |

---

## 2. ÂM THANH (SFX & AUDIO)
| Nhóm âm thanh | Nguồn / Tác giả | Giấy phép | Tệp sử dụng |
|---|---|---|---|
| **Dungeon & Combat SFX** | OpenGameArt / Kenney CC0 Audio Pack (`assets_src/_audio_cc0/`) | **CC0 (Public Domain)** | `Assets/Resources/Audio/sfx_slash.wav`, `Assets/Resources/Audio/sfx_hit.wav` và kho 29 hiệu ứng CC0 tại `assets_src/_audio_cc0/` |

---

## 3. PHÔNG CHỮ (TYPOGRAPHY)
| Phông chữ | Tác giả | Giấy phép | Tệp sử dụng |
|---|---|---|---|
| **VT323 Regular** | Peter Hull (Google Fonts) | **SIL Open Font License 1.1 (OFL)** | `Assets/Resources/Fonts/VT323-Regular.ttf` (hỗ trợ đầy đủ HUD & UI pixel art) |

---

## 4. CÔNG CỤ & THƯ VIỆN PHÁT TRIỂN
- **Unity 6 (`6000.0.85f2`)** — Universal Render Pipeline (URP 2D).
- **NUnit 3.14 & Microsoft.NET.Test.Sdk** — Kiểm thử tự động tách Engine (`Game.Core.Tests` & `Game.Presentation.Tests`).
- **PlantUML** — Biên dịch sơ đồ kiến trúc & UML 2.5 chuẩn mực (`docs/design/`).
