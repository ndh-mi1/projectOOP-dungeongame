# HƯỚNG DẪN ĐỒNG BỘ & PHỐI HỢP TÀI NGUYÊN (ASSET COORDINATION GUIDE)
<!-- Cập nhật: 2026-11-29 | Khớp 100% ASSET_MASTER_MANIFEST.json & Rule Đồng nhất Style -->
**Dự án:** Crystal Depths – Hầm Ngục Pha Lê  
**Mục tiêu:** Bảo đảm **tuyệt đối nhất quán thẩm mỹ (`100%` lưới khối `2x2`, không lệch phong cách *mixel / asset clash*, `0` khung hình đứng đơ)** giữa toàn bộ Thực thể, Môi trường, UI, FX, Âm thanh và Font tiếng Việt khi tích hợp vào Unity 6 (`PPU = 32`, Point Filter).

---

## 1. NGUYÊN TẮC CỐT LÕI: RULE ĐỒNG NHẤT STYLE (`non_2x2 = 0`)

Qua kiểm chứng pixel trực tiếp trên ổ đĩa (`assets_src/`), **toàn bộ `voxel-dungeon-pack-full` được vẽ trên lưới logic bán phân giải và xuất `2x` (`non_2x2 = 0`, thân `Knight` gốc `30x54px`, bản nâng cấp `34x62px`)**. Do đó nhóm khóa chặt quy tắc:

1. **Chuẩn bộ chính & các gói nâng cấp cùng mật độ `2x2` (`598` tệp tùy biến / `4.441` frames + Bộ Chính Voxel):**
   - **Bộ Chính chủ đạo:** `voxel-dungeon-pack-full` (`CC0` — nền gạch `blob47`, Props, Loot, UI 9-slice, Items, FX cơ bản).
   - **Bộ Hero hoàn chỉnh (`_staging_spritecook_2x2/heroes/`):** `87` sheets `80x80` (`610`f, `heroes_atlas.json`, `anchor [0.5, 0.075]`), đủ `idle`, `walk 8f`, `attack` (cả `Mage`), `cast`, `dash`, `guard` (`Knight`/`Dark Knight`), `interact`, `hurt 6-8f`, `stunned 8f`, `death` × `D/S/U`.
   - **Bộ Boss & Quái lớn (`_staging_boss_and_large_2x2/`):** `213` sheets (`1.578`f, `96x96–160x160`, `boss_large_atlas.json`) cho `3` Đại Boss + `7` quái nặng ký kèm đủ chiêu chuyển pha (`roar_summon`, `axe_throw`, `guard`, `cast_teleport`, `roar_charge`), `scorpion*` `charge 8f`, Mimic `disguise 1:1`/`awake`, `hurt 6-8f` và `stunned 8f`.
   - **Bộ Quái thường nâng cấp (`_staging_creatures_2x2/`):** `270` sheets `64x64` (`2.076`f, `creatures_2x2_atlas.json`) cho toàn bộ `15` loài quái thường (đủ `idle` kể cả `bat_idle`, `mushroom attack`, `eye/ghost walk`, `rat/bat` làm mới, `hurt 6-8f`, `stunned 8f`).
   - **Bộ Bổ sung (`_supplement_voxel/`):** `28` assets (`177`f, `supplement_atlas.json`) gồm `Merchant NPC` (`12` clip `80x80` `D/S/U` × `idle, walk, greet_trade, deal_complete`), `basalt_floor`, `wall_dart_shooter`, `altar_broken 96x64 x4f`, `title_banner 256x128 x4f`, `victory_altar_emblem`, `4` Boss FX cỡ lớn và `4` Status Overlays (`stun_stars`, `burn_flame`, `freeze_crystal`, `poison_drip`).
   - **Bộ Môi trường & Kiến trúc Map (`_staging_environment_2x2/`):** `736` PNG (`environment_upgrade_manifest.json`, `non_2x2 = 0`, `binary_alpha = True`) nâng cấp đồng bộ `tileset.png` (`709` ô `blob47`, `543/543` shoreline khớp gốc), `props/atlas.png` (`19` clip / `47`f `64x64`) và `6` bộ gạch/tường chuyên biệt cho Sunken Vault, Magma Forge, Royal Sanctum và bẫy tường `wall_dart_shooter`.
   - **Gói Icon đạt Style (`raven-fantasy-icons/32x32`):** Dữ liệu kiểm chứng thực tế cho thấy icon `32x32` của Raven dùng chung khối `2x2` và tông viền ấm khớp khít `voxel/items/`, đã chọn sẵn `25` ID tiêu chuẩn trong `raven_curated_map.json`.
2. **Loại bỏ khỏi ghép nhân vật các unit lệch nét ở 4 gói ngoài:**
   - `Tiny RPG Soldier/Orc` (`17x21px`, `22x15px`), `Free Characters` (`21x19px`), `2D Pixel Dungeon v2` (`15x14px`, `16x16px`) chỉ bằng `1/4–1/3` chiều cao `Voxel Knight` và dùng nét mảnh `1x1` + viền đen bao quanh; `Tiny Swords Units` (`52x71px`) mang nét chibi đầu to viền dày `2px`.
   - Toàn bộ các unit lệch nét trên **không đưa vào Scene** nhằm loại bỏ hoàn toàn lỗi *Asset Clashing*.
3. **Bộ HD (`_staging_hd/heroes/` — `104–116px`, lưới `1x1`):** Giữ làm gói dự phòng giai đoạn Polish, **chỉ kích hoạt thay thế** nếu hoàn tất nâng cấp đồng bộ ít nhất `14` loài quái gốc sang chung lưới `1x1`.

---

## 2. QUY CHUẨN RENDER, FONT TIẾNG VIỆT & ÂM THANH CC0

| Lớp kỹ thuật | Chuẩn bắt buộc trong Unity 6 (`URP 2D`) | Nguồn áp dụng thực tế |
|---|---|---|
| **Sprite Render** | `PPU = 32`, `Filter Mode = Point (no filter)`, `Compression = None`, Pixel Perfect Camera (`480x270` tham chiếu) | `voxel-dungeon-pack-full`, `_staging_spritecook_2x2`, `_supplement_voxel`, `raven 32x32` |
| **Góc nhìn & Lật hướng** | Top-down $\sim 60^\circ$; `3` hướng `down`, `side`, `up`; hướng trái dùng chung `side` + `SpriteRenderer.flipX = true` | `28/28` thực thể Bộ Chính + `3/3` Hero SpriteCook + `Merchant` |
| **8 Biome từ 2 nền gạch** | Tách 8 sắc độ bằng **URP Color Tint + 2D Lights** trên `floor_stone` / `floor_moss` + `basalt_floor` (cho R5 Solidify) | `tileset.png` + `environment/basalt_floor.png` |
| **Font chữ duy nhất** | **`VT323-Regular.ttf`** (`SIL OFL-1.1`) — đã kiểm chứng hiển thị `100%` dấu tiếng Việt (`Press Start 2P`, `PixelifySans`, `Jersey 10/15` bị loại do lỗi ô vuông thiếu glyph Việt) | `assets_src/_fonts_ofl/` |
| **Âm thanh CC0 Retro** | Đồng nhất âm sắc 8/16-bit Chiptune: `4` BGM `.ogg` vòng lặp + `25` SFX `.wav` (`44.1kHz`, lưu cài đặt Volume qua `profile.json`) | `assets_src/_audio_cc0/` (`AUDIO_MANIFEST.json`) |

---

## 3. KIẾN TRÚC OOP CHO TÍCH HỢP TÀI NGUYÊN (`ISpriteFrameProvider`)

```
┌─────────────────────────────────────────────────────────────────────────┐
│                          ISpriteFrameProvider                           │ <--- Hợp đồng Presentation (OCP / DIP)
└────────────────────────────────────▲────────────────────────────────────┘
      ┌──────────────┬───────────────┼───────────────┬──────────────┬─────────────────┐
┌─────┴────────┐ ┌───┴───────────┐ ┌─┴─────────────┐ ┌┴─────────────┐ ┌┴──────────────┐ ┌┴──────────────┐
│ VoxelAtlas-  │ │ Creeps2x2-    │ │ BossLarge2x2- │ │ HeroUpgrade- │ │ Supplement-   │ │ RavenIcon-    │
│ Adapter      │ │ AtlasAdapter  │ │ AtlasAdapter  │ │ 2x2Adapter   │ │ AtlasAdapter  │ │ CacheAdapter  │
│ (tiles/item) │ │ (creatures2x2)│ │ (boss_large)  │ │ (heroes_atlas)│ │ (_supplement) │ │ (curated fb*) │
└──────────────┘ └───────────────┘ └───────────────┘ └──────────────┘ └───────────────┘ └───────────────┘
```

- **Chứng minh OCP trong vấn đáp:** Tầng `Game.Core` hoàn toàn không biết đến Sprite hay Audio; tại `Game.Presentation`, `ActorView` và `HudView` chỉ gọi qua `ISpriteFrameProvider`. Khi muốn chuyển toàn bộ Hero/Quái/Boss từ `Voxel gốc` $\rightarrow$ `Upgrade 2x2` (`heroes_atlas.json`, `boss_large_atlas.json`, `creatures_2x2_atlas.json`) $\rightarrow$ `HD 1x1`, chỉ thay cấu hình khởi tạo Adapter trong `GameBootstrap`, **0 dòng code gameplay phải sửa**.
