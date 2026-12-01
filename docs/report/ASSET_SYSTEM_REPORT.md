# BÁO CÁO KỸ THUẬT HỆ THỐNG TÀI NGUYÊN (ASSET SYSTEM REPORT)
**Học phần:** Lập trình hướng đối tượng (MI4090) – K69, Khoa Toán – Tin, ĐHBK Hà Nội  
**Dự án:** Crystal Depths – Hầm Ngục Pha Lê  
**Thành viên:** Nguyễn Đình Huy (MSSV: 202418918 – TV1) & Nguyễn Công Huy (MSSV: 202418914 – TV2)  
**Ngày chốt bộ tài nguyên:** 2026-11-29 | **Phiên bản đối chiếu:** Commit Core sạch `ea923fb` (`0` thay đổi C#) | **Manifest Hợp nhất:** [ASSET_MASTER_MANIFEST.json](file:///d:/project/projectOOPnew/assets_src/ASSET_MASTER_MANIFEST.json)

---

## CHƯƠNG 1: MỤC TIÊU, BÀI TOÁN TÀI NGUYÊN & ĐẶC TẢ CHIỀU XUÔI [$A \rightarrow B$]

### 1.1 Bối cảnh bài toán & Yêu cầu Rubric K69
Theo đặc tả [01_CONTENT_BIBLE.md](file:///d:/project/projectOOPnew/docs/plan/01_CONTENT_BIBLE.md) và [03_UIUX_ART_DIRECTION.md](file:///d:/project/projectOOPnew/docs/plan/03_UIUX_ART_DIRECTION.md), hệ thống tài nguyên của *Crystal Depths* phải đáp ứng đồng thời:
1. **Đủ khối lượng nội dung:** `10` PCU (`8` tầng chiến dịch qua `4` nhóm Biome chính + `2` chế độ Endless Descent & Boss Rush), `8` loại phòng (`Start`, `Combat`, `Treasure`, `Shop`, `Altar`, `Trap`, `Boss`, `Exit`), `3` lớp Hero (`Knight`, `Mage`, `Dark Knight`), `7` họ `IEnemyAI`, `5` Kỹ năng chủ động, `5` Phản ứng nguyên tố (`R1–R5`), và `10` màn hình UI.
2. **Đủ trải nghiệm Game Feel:** Phản hồi thị giác (VFX, hit-flash, i-frames, vòng cảnh báo Boss), thính giác (`4` BGM `.ogg` theo Biome + `25` SFX `.wav` theo sự kiện), và Font chữ pixel hiển thị trọn vẹn giao diện tiếng Việt nạp từ JSON `StreamingAssets/Data/`.
3. **Rule cứng chống "Asset Clashing":** Tất cả asset hiển thị cạnh nhau phải **đồng nhất phong cách, mật độ điểm ảnh và tỷ lệ không gian** (`PPU = 32`, Point Filter, `Compression = None`).

```mermaid
flowchart LR
    Spec["Đặc tả 10 PCU & Game Feel (A)"] --> Rule["Rule Đồng nhất Style 2x2 (PPU=32)"]
    Rule --> Voxel["Bộ Chính: voxel-dungeon-pack-full (Quái, Tiles blob47, UI, FX, Items)"]
    Rule --> Hero2x2["Bộ Hero Hoàn chỉnh 2x2: _staging_spritecook_2x2 (87 sheets)"]
    Rule --> Boss2x2["Bộ Boss & Quái lớn 2x2: _staging_boss_and_large_2x2 (213 sheets)"]
    Rule --> Creep2x2["Bộ 15 Quái thường 2x2: _staging_creatures_2x2 (270 sheets)"]
    Rule --> Supp["Bộ Bổ sung 2x2: _supplement_voxel (28 assets / 177f: Merchant 80, Arch Banner, VFX, Status)"]
    Rule --> Env2x2["Bộ Môi trường & Map 2x2: _staging_environment_2x2 (736 PNG: 709 tiles, 19 props, 6 biomes)"]
    Rule --> Raven["Icon 32x32 chọn lọc: raven-fantasy-icons (25 IDs, raven_curated_map.json)"]
    Rule --> AudioFont["Bổ sung hoàn thiện: _audio_cc0 (4 BGM + 25 SFX) & _fonts_ofl (VT323)"]
    Voxel & Hero2x2 & Boss2x2 & Creep2x2 & Supp & Env2x2 & Raven & AudioFont --> Master["ASSET_MASTER_MANIFEST.json"] --> Adapter["Presentation Layer: ISpriteFrameProvider, TilemapView & AudioManager (B)"]
```

### 1.2 Sơ đồ Tách lớp OOP cho Hệ thống Nạp Tài nguyên
Tầng lõi `Game.Core` ($28$ lớp/kiểu sạch, `0 using UnityEngine`) chỉ quản lý `ActorState` (`Idle`, `Move`, `Attack`, `Hurt`, `Stunned`, `Dead`), `Facing` và sự kiện `IGameEventBus`. Việc giải mã `atlas.json`, chọn hướng `down/side/up`, lật `flipX` khi đi trái và phát âm thanh nằm trọn tại `Game.Presentation` thông qua `ISpriteFrameProvider` (áp dụng **DIP** & **OCP**).

---

## CHƯƠNG 2: HIỆN THỰC & KIỂM KÊ THỰC TẾ TRÊN Ổ ĐĨA [$B \rightarrow A$]

### 2.1 Thẩm định Rule Đồng nhất Style trên 6 gói đã khảo sát
Phép đo trực tiếp kích thước thân nhân vật thực (`getbbox()`) và kiểm tra tính đồng nhất khối `2x2` trên [assets_src/](file:///d:/project/projectOOPnew/assets_src) cho kết quả rõ rệt:

| Bộ nguồn trên đĩa | Mật độ lưới | Kích thước thân thực tế (px) | Đánh giá đồng nhất | Hành động xử lý |
|---|---:|---:|---|---|
| [voxel-dungeon-pack-full](file:///d:/project/projectOOPnew/assets_src/voxel-dungeon-pack-full) | Khối `2x2` (`non_2x2 = 0`) | Knight `30x54`, Orc `36x52`, Goblin `34x38`, Golem `82x94` | **CHUẨN GỐC (`100%`)** | Bộ khung nền tảng cho toàn game (`709` tiles `blob47`, `24` quái/boss, `19` props, `22` loot, `17` FX, `36` UI) |
| [raven-fantasy-icons](file:///d:/project/projectOOPnew/assets_src/raven-fantasy-icons) (`32x32`) | Khối `2x2` | Khung `32x32` khít `slot_normal` | **ĐẠT (`100%`)** | Chọn lọc `25` icon chuẩn trong [raven_curated_map.json](file:///d:/project/projectOOPnew/assets_src/_supplement_voxel/raven_curated_map.json) + xuất `4` bảng `fb1..fb2192` |
| [_staging_spritecook_2x2](file:///d:/project/projectOOPnew/assets_src/_staging_spritecook_2x2/heroes) | Khối `2x2` (`non_2x2 = 0`) | Knight `34x62`, Mage `36x72`, Dark Knight `40x58` | **ĐẠT (`100%`)** | Bộ `3` Hero đủ `87` sheets (`610`f, `80x80`, thêm `guard`, `interact`, `mage attack`, `hurt 6-8f`, `stunned 8f`) |
| [_staging_boss_and_large_2x2](file:///d:/project/projectOOPnew/assets_src/_staging_boss_and_large_2x2/boss_large_atlas.json) | Khối `2x2` (`non_2x2 = 0`) | `3` Đại Boss (`100–118 x 96–128`), `7` Quái lớn (`60–90 x 70–108`) | **ĐẠT (`100%`)** | `213` sheets (`1.578`f, `96–160px`, thêm Boss phases, `scorpion* charge`, Mimic `1:1 disguise`, `stunned 8f`) |
| [_staging_creatures_2x2](file:///d:/project/projectOOPnew/assets_src/_staging_creatures_2x2/creatures_2x2_atlas.json) | Khối `2x2` (`non_2x2 = 0`) | `15` Quái thường (`32–54 x 28–62`, `64x64` canvas) | **ĐẠT (`100%`)** | `270` sheets (`2.076`f), nâng cấp toàn bộ `15` loài đủ `6` State (`+bat idle`, `+mushroom attack`, `+eye/ghost walk`, `hurt 6-8f`, `stunned 8f`) |
| [_staging_environment_2x2](file:///d:/project/projectOOPnew/assets_src/_staging_environment_2x2/environment_upgrade_manifest.json) | Khối `2x2` (`non_2x2 = 0`) | Tile `32x32` (`floor` lum `60.91`/`62.84`), Prop `64x64` | **ĐẠT (`100%`)** | `736` PNG (`709` tiles `blob47`, `19` props/`47`f, `6` biome packs, `543/543` shoreline khớp gốc) |
| [_supplement_voxel](file:///d:/project/projectOOPnew/assets_src/_supplement_voxel) | Khối `2x2` (`non_2x2 = 0`) | `Merchant 80` (`46x64`), `Title Arch 256x128`, Boss FX `80–128`, Status FX `48` | **ĐẠT (`100%`)** | `28` asset (`177`f): `Merchant` `12` clip, R5 Basalt, Gothic Banner `4f`, Boss VFX & `4` Status Overlays |
| `tiny-rpg-soldier-orc`, `free-characters`, `2d-pixel-dungeon-v2`, `tiny-swords` | Lưới `1x1` mảnh / viền dày `2px` | `15x14`, `17x21`, `21x19` (chibi nhỏ `1/4`) hoặc `52x71` (chibi đầu to) | **LỆCH STYLE** | Giữ nguyên trên ổ đĩa (Rule 9), **cấm ghép unit nhân vật** vào game |
| [_staging_hd/heroes](file:///d:/project/projectOOPnew/assets_src/_staging_hd/heroes) | Lưới `1x1` chi tiết cao | `Knight 104px`, `Mage 112–116px`, `Dark Knight 104px` | **CHỜ POLISH** | Lưu dự phòng `33` sheets; chỉ bật khi nâng đủ `14` loài quái gốc lên `1x1` |

`[Trang BC: Asset-Ch2.1 | Tệp nguồn: ASSET_MASTER_MANIFEST.json | Chỉ số thực đo: 598 thực thể/VFX (4.441f) + 736 PNG môi trường + 106 Voxel UI/Item/Loot/FX + 25 Raven + 29 Audio + 1 Font | non_2x2 = 0, frozen = 0]`

### 2.2 Pipeline Nâng cấp 3 Hero (`SpriteCook MCP` + Chuẩn hóa `2x2` Đầy đủ Chiêu thức)
1. **Giữ đúng linh hồn thiết kế gốc:** Trích `5` khung tham chiếu đơn lẻ từ Bộ Chính (`knight_down/side`, `mage_down`, `dark_knight_down`, `orc_down`) truyền qua `style_asset_ids` tới **SpriteCook MCP (`gemini-nano-banana-2.1`, `pixel=true`)**, tiêu thụ `36/40` credit (`12` credit × `3` Hero, còn `4` credit) để sinh `3` tấm `Down / Side / Up` bám đúng tỷ lệ giáp, T-visor, màu sắc Voxel.
2. **Mở rộng trọn bộ `87` sheets / `610` frames (`80x80`):** Từ nền `45` clip khởi tạo ban đầu (`Idle`, `Walk`, `Attack`/`Cast`, `Hurt`, `Death`), bổ sung hoàn chỉnh toàn bộ `Dash 6f`, `Guard 6f` (`knight`/`dark_knight`), `Interact 6f` (uống bình/mở rương/tế đàn cho cả `3` Hero), `Mage Attack 6f` cận chiến, `Mage Walk 8f`, `Hurt 6-8f` và `Stunned 8f` xoay sao 360° (`heroes_atlas.json`). Mọi frame đều qua kiểm tra `assert non_2x2 == 0`, alpha nhị phân (`0/255`) và `0` frame đứng đơ.

### 2.3 Hoàn thiện Phần Bổ sung (`_supplement_voxel/`), Âm thanh (`_audio_cc0/`) & Font Tiếng Việt (`_fonts_ofl/`)
- **Đồ họa bổ sung (`28` assets / `177` frames chuẩn `2x2` trong [supplement_atlas.json](file:///d:/project/projectOOPnew/assets_src/_supplement_voxel/supplement_atlas.json)):**
  - `Merchant NPC` (`12` clip `80x80` cho `down/side/up` × `idle 8f`, `walk 8f`, `greet_trade 8f`, `deal_complete 6f`), `altar_broken` (`96x64 x4f`), `wall_dart_shooter` (`4f`), `basalt_floor` (`4` biến thể cho `R5 Solidify`), Boss VFX cỡ đại (`telegraph_ring_play 128x128`, `cracked_ground_play 112x112`, `sword_wave_play 80x80`, `axe_spin_play 96x96`), `4` Status Overlays (`stun_stars`, `burn_flame`, `freeze_crystal`, `poison_drip`), `3` `crystal_shard_*` (`8f`, đã khử hoàn toàn `9` cặp đứng đơ bằng ánh sáng lấp lánh `2x2`), `title_banner` Gothic Arch (`256x128 x4f`) và `victory_altar_emblem` (`96x96`).
- **Âm thanh Chiptune CC0 ([AUDIO_MANIFEST.json](file:///d:/project/projectOOPnew/assets_src/_audio_cc0/AUDIO_MANIFEST.json)):**
  - Tổng hợp sạch bằng Python PCM `44.1 kHz` + FFmpeg Libvorbis: `4` BGM vòng lặp `.ogg` (`bgm_crypt.ogg` `21.333s`, `bgm_fungal.ogg` `19.200s`, `bgm_forge.ogg` `16.000s`, `bgm_boss.ogg` `13.714s`) và đầy đủ `25` file `.wav` (`44.1 kHz` mono) trùng khớp từng sự kiện kế hoạch; `ffprobe` PASS `29/29` stream.
- **Font chữ Pixel Việt hóa ([_fonts_ofl/VT323-Regular.ttf](file:///d:/project/projectOOPnew/assets_src/_fonts_ofl/VT323-Regular.ttf)):**
  - Thử nghiệm render thực tế `5` font pixel OFL từ `github.com/google/fonts`: `PressStart2P`, `PixelifySans`, `Jersey10`, `Jersey15` đều thiếu glyph tiếng Việt có dấu (`□`); duy nhất **`VT323-Regular.ttf` (`SIL OFL-1.1`)** hiển thị trọn vẹn `100%` dấu tiếng Việt (`49/49` ký tự/dấu kiểm thử không lỗi ô vuông).

`[Trang BC: Asset-Ch2.3 | Tệp nguồn: assets_src/_audio_cc0/AUDIO_MANIFEST.json & assets_src/_fonts_ofl/VT323-Regular.ttf | Chỉ số: 28 assets (177f) + 29 audio + 1 font VN verified]`

### 2.4 Nâng cấp Quy mô & Uy lực `3` Đại Boss + `7` Quái Lớn (`213` sheets, `1.578` frames)
Qua phép đo thân gốc (`Down Idle`), `orc_chieftain` chỉ đạt `36x52px`, `dark_knight` trùm cuối dùng chung hero chỉ `30x54px`, còn `golem` và `golem_magma` trùng hình `82x94px`. Dự án phân tách các luồng chế tác trên lưới `2x2` (`non_2x2 = 0`, alpha nhị phân `0/255`), bảo toàn khối vát Voxel (cấm viền đen hoạt hình dày) và tạo thang tỷ lệ phân cấp rõ rệt so với Hero `Knight` (`34x62px`):

| Thực thể | Vai trò (`01_CONTENT_BIBLE`) | Frame | Thân gốc $\rightarrow$ Mới (px) | Mức tăng diện tích | Clip & Hướng (`D/S/U`) |
|---|---|---:|---:|---:|---|
| `orc_chieftain` | **Boss Tầng 4** (`PCU 4`) | `128x128` | `36x52` $\rightarrow$ `102x96` | **`5.23x`** | `24` sheets (`186`f): `idle, walk, attack, roar_summon, axe_throw, hurt 6f, stunned 8f, death` |
| `golem_magma` | **Colossus Boss T7** (`PCU 7`) | `160x160` | `82x94` $\rightarrow$ `118x128` | **`1.96x`** | `21` sheets (`162`f): `idle, walk, slam 10f, roar_charge, hurt 6f, stunned 8f, death` |
| `dark_knight_boss` | **Final Boss T8** (`PCU 8`) | `128x128` | `30x54` $\rightarrow$ `100x104` | **`6.42x`** | `24` sheets (`186`f): lõi pha lê tím ngực, `guard`, `cast_teleport`, `hurt 6f`, `stunned 8f`, `death` |
| `golem` | **Stone Golem Elite** (`PCU 3`) | `144x144` | `82x94` $\rightarrow$ `90x108` | `1.26x` | `18` sheets (`144`f): đá granite rêu + rune ngọc, `hurt 6f`, `stunned 8f` |
| `orc` & `hobgoblin` | **Heavy ChaseAI** (`T3–T6`) | `96x96` | `36x52` $\rightarrow$ `64x70` / `34x38` $\rightarrow$ `60x70` | `2.39x` / `3.25x` | `36` sheets (`276`f, `18`/`138` mỗi loài): giáp gai sừng, `hurt 6f`, `stunned 8f` |
| `scorpion` & `scorpion_red` | **ChargeAI** (`T4–T7`) | `112x112` | `32x50` $\rightarrow$ `78x92` | **`4.49x`** | `42` sheets (`312`f, `21`/`156` mỗi loài): mai giáp đốt, **`charge 8f`** (phóng 300%), `stunned 8f` |
| `mimic` & `mimic_gold` | **AmbushAI** (`T2–T7`) | `96x96` | `38x44` $\rightarrow$ `74x70` | **`3.10x`** | `48` sheets (`312`f, `24`/`156` mỗi loài): **`disguise 4f` `1:1`**, **`awake 6f`**, `hop 8`, `bite 6`, `stunned 8f` |

`[Trang BC: Asset-Ch2.4 | Tệp nguồn: assets_src/_staging_boss_and_large_2x2/boss_large_atlas.json | Chỉ số: 10 thực thể / 213 sheets / 1.578 frames / non_2x2 = 0]`

### 2.5 Hoàn thiện Thẩm mỹ Tối đa, Đóng kín Thao tác & Mượt hóa `0` Frame Đứng Đơ (`28/28` Thực thể + NPC/VFX)
Để triệt tiêu toàn bộ khoảng trống hành động, khung hình lặp đứng đơ và sự chênh lệch chi tiết giữa Hero/Boss mới với `15` quái thường gốc, hệ thống đã được hoàn thiện đồng bộ cả **5 trụ nâng cấp `2x2`** (mọi clip hành động đều đạt tối thiểu `6–10` frames và `>= 5` pixel logic dịch chuyển giữa mọi cặp khung liên tiếp):
1. **3 Hero (`87` sheets / `610`f):** Bổ sung `dash 6f`, `cast 6f` (`knight`/`dark_knight`), `guard 6f` (`knight`/`dark_knight`), `interact 6f` (uống bình/mở rương/bàn tế cho cả `3` Hero), `attack 6f` cận chiến cho `mage`, `walk 8f` cho `mage`, `hurt 6-8f` và `stunned 8f` D/S/U trên [heroes_atlas.json](file:///d:/project/projectOOPnew/assets_src/_staging_spritecook_2x2/heroes/heroes_atlas.json).
2. **Boss Phase Skills, ChargeAI, Mimic `1:1` & Stunned (`213` sheets / `1.578`f):** Bổ sung `roar_summon 8f` + `axe_throw 8f` (`orc_chieftain`), `guard 6f` + `cast_teleport 8f` (`dark_knight_boss`), `roar_charge 6f` (`golem_magma`), **`charge 8f`** (`scorpion`, `scorpion_red` 3f giậm cát + 5f phóng 300%), rương ngụy trang `disguise 4f` khít `74x70px` `1:1` + `awake 6f` (`mimic`, `mimic_gold`), `hurt 6-8f` và `stunned 8f` cho đủ `10` thực thể.
3. **15 Quái Thường Nâng Cấp (`270` sheets / `2.076`f tại [creatures_2x2_atlas.json](file:///d:/project/projectOOPnew/assets_src/_staging_creatures_2x2/creatures_2x2_atlas.json)):** Làm mới `rat` (`12x22` $\rightarrow$ `38x34`) & `bat` (`24x16` $\rightarrow$ `54x34`, thêm **`idle 8f`** tách khỏi `fly`), bổ sung **`attack 8f`** (phun bào tử) cho `3` loài `mushroom_*`, **`walk 8f`** cho `eye` & `ghost`, nâng nét `skeleton` (`22x46` $\rightarrow$ `36x54`), `goblin` (`34x38` $\rightarrow$ `38x48`), `mage_frost` (`26x50` $\rightarrow$ `38x62`), `spider` (`40x32` $\rightarrow$ `50x40`), `4` `slime_*` kèm `hurt 6-8f` & `stunned 8f` cho đủ `15/15` loài.
4. **NPC Thương Nhân, UI Cổng Vòm Gothic, Boss VFX cỡ lớn & `4` Status Overlays (`28` asset / `177`f tại [supplement_atlas.json](file:///d:/project/projectOOPnew/assets_src/_supplement_voxel/supplement_atlas.json)):** Nâng cấp `Merchant` lên `80x80` (`46x64px`, mang ba lô da, bình máu/mana, cuộn giấy, pha lê lam và đèn lồng đồng vàng) đủ `12` clip `D/S/U` (`idle 8f`, `walk 8f`, `greet_trade 8f`, `deal_complete 6f`); dựng lại `title_banner` (`256x128 x4f`), mở cỡ `axe_spin` (`96x96`), `sword_wave` (`80x80`), `telegraph_ring` (`128x128`), `cracked_ground` (`112x112`), `altar_broken` (`96x64 x4f`), và thêm `stun_stars_play`, `burn_flame_play`, `freeze_crystal_play`, `poison_drip_play`.

5. **Bộ Môi trường, Kiến trúc Xây dựng Map & Biome (`736` PNG tại [environment_upgrade_manifest.json](file:///d:/project/projectOOPnew/assets_src/_staging_environment_2x2/environment_upgrade_manifest.json)):** Nâng cấp đồng bộ bản `drop-in 100%` cho `tileset.png` (`512x1440`, `709` ô `blob47`: đá lát `floor_stone` `4x4` không lộ lưới, rêu ẩm `floor_moss`, tường vát gờ `wall_top`, khối xây `wall_face_upper/lower` + `mossy`, vực thẳm phân tầng `pit`, nước/caustic/dung nham động `4f`, `trap_spikes 6f`, `trap_plate 2f`, `stairs_down`), `props/atlas.png` (`384x1216`, `19` clip / `47`f gồm `door_wood/iron_open`, `portcullis_raise`, `pillar`, `brazier`, `torch`, `altar_pulse`, `crystal`), và `6` gói Biome chuyên biệt (`sunken_wet_floor_4x4`, `forge_basalt_floor_4x4`, `forge_wall_face_strip`, `sanctum_royal_floor_4x4`, `sanctum_wall_face_strip`, `wall_dart_shooter`).

`[Trang BC: Asset-Ch2.5 | Tệp nguồn: 5 manifest JSON hợp nhất | Tổng 2x2: 598 thực thể/VFX (4.441f) + 736 PNG môi trường | non_2x2 = 0 | 0 frame đơ]`

---

## CHƯƠNG 3: THỰC NGHIỆM NHIỄU LOẠN ($\Delta$) & ĐÁNH ĐỔI THIẾT KẾ ($W$)

### 3.1 Thử nghiệm Nhiễu loạn ($\Delta$ - Blast Radius)
1. **$\Delta_1$ — Chuyển đổi bộ Hero/Boss/Quái giữa `Voxel gốc` $\leftrightarrow$ `Upgrade 2x2` (`heroes` + `boss_large` + `creatures_2x2`) $\leftrightarrow$ `HD 1x1`:**
   - *Vùng ảnh hưởng:* Chỉ đổi đường dẫn manifest nạp vào `ISpriteFrameProvider` trong `GameBootstrap.cs` (và đặt `PPU = 44` riêng cho prefab nếu dùng `HD 1x1`).
   - *Tính đóng kín (OCP):* Toàn bộ `Game.Core` (`RoguePlayer`, `CombatResolver`, `ActorStateMachine`) và `ActorView` giữ nguyên `100%`, `0` dòng C# nghiệp vụ bị chạm.
2. **$\Delta_2$ — Thay đổi quy ước hiển thị 8 Biome hoặc bổ sung 1 PCU mới:**
   - Chỉ thêm 1 cấu hình màu `URP Tint` + 1 file dữ liệu tầng JSON (`StreamingAssets/Data/`) trên gói drop-in `_staging_environment_2x2/` (`tileset.png` `709` ô `blob47`, `543/543` shoreline khớp gốc) và `6` gói Biome chuyên biệt (`sunken_wet_floor_4x4`, `forge_basalt_floor_4x4`, `forge_wall_face_strip`, `sanctum_royal_floor_4x4`, `sanctum_wall_face_strip`, `wall_dart_shooter`), không sửa bất kỳ dòng code `TilemapView` hoặc `ITileQuery` nào.

### 3.2 Phản biện Đánh đổi Thiết kế ($W$ - Trade-off Defense)
1. **Giữ chuẩn lưới `2x2` (`PPU = 32`) cho toàn bộ `598` sheets thực thể/VFX + `736` PNG môi trường thay vì chuyển sang `1x1 HD` (`_staging_hd`):**
   - *Phương án chọn:* Thống nhất `2x2` trên cả `28/28` thực thể, `Merchant`, VFX và toàn bộ `tileset.png` (`blob47`) + `props/atlas.png` để triệt tiêu hoàn toàn lỗi *mixel*.
   - *Phương án loại bỏ:* Ép chạy trộn Hero `1x1` (`104–116px`) với tileset & UI `2x2` gốc.
   - *2 nhược điểm chấp nhận:* (i) Độ sắc nét từng cạnh nhỏ bị giới hạn theo bước `2x2` siêu điểm ảnh; (ii) Khi Hero nhặt `5` loại vũ khí khác nhau (`dagger`, `mace`, `spear`, `bow`, `staff`), hệ thống thể hiện sự khác biệt qua icon UI + FX đòn đánh (`arrow_play`, `slash_play`, `sword_wave_play`) thay vì vẽ `5` bộ body spritesheet riêng cho từng vũ khí × từng Hero.
2. **Dùng `tileset.png` `blob47` nâng cấp + `6` gói Biome chuyên biệt & `URP Tint` thay cho vẽ `8` tileset độc lập (`8 x 709 = 5.672` ô):**
   - *2 nhược điểm chấp nhận:* (i) Không gian lưu trữ & công bảo trì giữ gọn ở `736` PNG thay vì nhân `8x` số ô autotile nước/lửa lặp lại; (ii) Các tầng trung gian (`T1–T2`, `T3–T6`) vẫn cần hiệu chuẩn thông số Saturation/Light intensity trên URP 2D để tối ưu tương phản bẫy và đạn trên nền tối (`lum ~60.91–62.84`).

---

## CHƯƠNG 4: BẢNG TRUY VẾT HAI CHIỀU TÀI NGUYÊN [$A \leftrightarrow B$]

| Yêu cầu / Đặc tả (A) | Tài nguyên thực tế trên đĩa (B) | Vị trí / Manifest | Kiểm chứng nghiệm thu |
|---|---|---|---|
| **3 Hero đủ 6 State + `Dash`/`Cast`/`Guard`/`Interact`** | `Knight`, `Mage`, `Dark Knight` (`87` sheets / `610`f, `80x80`) đủ `hurt 6-8f` & `stunned 8f` | `_staging_spritecook_2x2/heroes/heroes_atlas.json` | `non_2x2 = 0`, `0` frame đơ, kiểm `verify_smooth_and_actions`, `final_18` |
| **3 Đại Boss & 7 Quái lớn (`Phase + Charge + Stunned`)** | `213` sheets / `1.578`f: `roar_summon`, `axe_throw`, `guard`, `cast_teleport`, `roar_charge`, `scorpion* charge`, Mimic `disguise 1:1`/`awake`, `hurt 6-8f`, `stunned 8f` | `_staging_boss_and_large_2x2/boss_large_atlas.json` | Kiểm trực quan `final_13`, `final_14`, `verify_max_boss_extra`, `final_18` |
| **15 Quái thường (`7` AI, đủ 6 State)** | `270` sheets / `2.076`f (`64x64`): làm mới `rat`/`bat` (`+bat_idle`), thêm `mushroom attack`, `eye/ghost walk`, `hurt 6-8f` & `stunned 8f` đủ `15/15` loài | `_staging_creatures_2x2/creatures_2x2_atlas.json` | Kiểm trực quan `verify_max_creeps_a/b`, `final_15`, `final_18` |
| **Boss Mechanics, Status Overlays & Arch UI** | `axe_spin 96`, `sword_wave 80`, `telegraph_ring 128`, `cracked_ground 112`, `altar_broken 96x64`, `title_banner 256x128 x4f`, `4` Status FX | `_supplement_voxel/supplement_atlas.json` | Kiểm `28/28` asset đạt `non_2x2 = 0` tại `verify_max_supp_vfx`, `final_16` |
| **10 PCU, 8 Phòng, R5 Solidify, 3 Shards** | `709` tiles `blob47`, `19` props, `basalt_floor`, `wall_dart_shooter`, `merchant` (`12` clip `80x80` `D/S/U` + trade/deal), `3` `crystal_shard_*` | `tileset.json`, `autotile.json`, `_supplement_voxel/` | Kiểm tra phòng `blob47` (`final_02`) & Merchant (`verify_max_merchant`, `final_17`) |
| **5 Kỹ năng, 5 Phản ứng, 20 Luật Item** | `17` FX gốc + `31` `voxel/items` + `22` `loot` + `25` icon chọn lọc từ `Raven 32x32` | `fx/atlas.json`, `raven_curated_map.json`, `raven_catalog/` | Ghép vừa `slot_normal` tại `final_07`, `final_11` |
| **10 Màn hình UI & Font tiếng Việt** | `36` mảnh 9-slice + `title_banner` `4f` + `victory_altar_emblem` + `VT323-Regular.ttf` (`OFL-1.1`) | `ui/ui.json`, `_supplement_voxel/ui/`, `_fonts_ofl/` | Render đủ dấu tiếng Việt `0` ô vuông (`font_vi_verify`) |
| **Audio CC0 (`4` BGM + `25` SFX)** | `4` `.ogg` (`13.71s–21.33s` loop) + `25` `.wav` (`44.1 kHz` mono) | `_audio_cc0/AUDIO_MANIFEST.json` | `ffprobe` PASS `29/29` stream hợp lệ |

| **Bộ Môi trường, Tường, Gạch & Biome `2x2`** | `736` PNG (`709` tiles `blob47`, `543/543` shoreline khớp gốc, `19` props/`47`f `64x64`, `6` gói Biome) | `_staging_environment_2x2/environment_upgrade_manifest.json` | Kiểm `non_2x2 = 0`, `frozen = 0`, `final_19`, `final_20` |
| **Tổng hợp Trình bày & Tích hợp Hệ sinh thái M3** | Khớp `100%` toàn bộ thực thể + bản đồ + HUD 9-slice + Raven + Audio + Font VT323 | [ASSET_MASTER_MANIFEST.json](file:///d:/project/projectOOPnew/assets_src/ASSET_MASTER_MANIFEST.json) | `final_master_asset_audit`, `final_21`, `final_22` |

---

## CHƯƠNG 5: MỨC ĐỘ HOÀN THIỆN & KẾ HOẠCH TÍCH HỢP M3

- **Tình trạng hiện tại:** Toàn bộ hệ sinh thái tài nguyên đã chốt và kiểm toán đạt **`100%` PASS (`0` lỗi `non_2x2`, `0` alpha bán trong suốt, `0` frame đơ, `0` file thiếu)** tại [ASSET_MASTER_MANIFEST.json](file:///d:/project/projectOOPnew/assets_src/ASSET_MASTER_MANIFEST.json): **`598` sheets thực thể/NPC/VFX (`4.441` frames) + `736` PNG môi trường/props/biome + `106` entry Voxel UI/Items/Loot/FX + `25` icon Raven + `29` tệp Audio CC0 + `1` Font Việt `VT323`** (`0` sửa đổi C#, giữ nguyên `98` `[Test]` / `103` test cases và `28` lớp sạch tại `ea923fb`).
- **Bước kế tiếp khi sang Giai đoạn M3 (Unity Presentation):**
  1. Dựng cấu trúc `Assets/Art/`, `Assets/Audio/`, `Assets/Fonts/`, `Assets/StreamingAssets/Data/` nạp có chọn lọc theo danh sách `activeProductionPacks` trong [ASSET_MASTER_MANIFEST.json](file:///d:/project/projectOOPnew/assets_src/ASSET_MASTER_MANIFEST.json) (loại `4` gói ngoài bị lệch style để tối ưu dung lượng build $\le 3$p Clean-room).
  2. Triển khai Editor Tool `AtlasAnimationBuilder.cs` (theo [atlas-animation-pipeline](file:///d:/project/projectOOPnew/.agents/skills/atlas-animation-pipeline/SKILL.md)) và `TilemapView` đọc trực tiếp `ASSET_MASTER_MANIFEST.json` cùng `5` manifest thành phần để tự động sinh `.anim`, `AnimatorOverrideController` và bảng `blob47` với `PPU = 32`, `FilterMode.Point`.
  3. Sinh TextMeshPro Font Asset từ `VT323-Regular.ttf` với dải Unicode tiếng Việt đầy đủ để hiển thị chuỗi JSON.
