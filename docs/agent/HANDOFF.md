# SỔ GIAO TIẾP & BÀN GIAO VIỆC LIÊN THÀNH VIÊN (HANDOFF LOG)
<!-- Quy tắc: CHỈ THÊM DÒNG MỚI Ở DƯỚI, KHÔNG SỬA DÒNG CŨ. MỖI MỤC CÓ NGÀY VÀ TÊN NGƯỜI GỬI -->

Tài liệu này ghi lại các thông báo chuyển giao, thay đổi hợp đồng giao tiếp (Interface), rủi ro phát hiện hoặc yêu cầu hỗ trợ giữa **Nguyễn Đình Huy (TV1)** và **Nguyễn Công Huy (TV2)**.

---

### [2026-11-19][Đình Huy] Thiết lập hợp đồng va chạm `ITileQuery`
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã chuẩn bị đặc tả interface `ITileQuery` tại `src/Game.Core/Contracts/ITileQuery.cs`. Phân hệ Combat và AI của mình sẽ chỉ gọi hàm `bool IsWalkable(int x, int y)` và `bool IsOpaque(int x, int y)`. Bạn hãy cho lớp `Floor` bên module World cài đặt interface này nhé.
- **Hạn cần khớp:** Mốc M1 (Giữa Tuần 3).

### [2026-11-19][Công Huy] Thiết lập sự kiện nhặt đồ & rơi trang bị qua `GameEventBus`
- **Gửi tới:** Nguyễn Đình Huy (TV1)
- **Nội dung:** Bên mình sẽ lắng nghe sự kiện `OnEnemyKilled(EnemyKilledEvent e)` từ EventBus của bạn để tính toán rơi đồ (`LootRoller`). Khi quái chết, bạn nhớ bắn sự kiện kèm tọa độ `GridPos` và mã định danh quái vật nhé.
- **Hạn cần khớp:** Mốc M1 (Giữa Tuần 3).

### [2026-11-19][Cả hai] Thống nhất hạ tầng Agent & Quy tắc Commit
- **Nội dung:** Hai bạn đã chốt tiền tố commit `[Đình Huy]:` và `[Công Huy]:`, toàn bộ tài liệu quy hoạch và các script kiểm tra tự động đã sẵn sàng cho Phase P0.

### [2026-11-24][Đình Huy] Hoàn thiện hợp đồng IDamageable, IMovable và cây thực thể Actor
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã hoàn thành các interface [IDamageable.cs](file:///d:/project/projectOOPnew/src/Game.Core/Contracts/IDamageable.cs), [IMovable.cs](file:///d:/project/projectOOPnew/src/Game.Core/Contracts/IMovable.cs) và lớp cơ sở [Actor.cs](file:///d:/project/projectOOPnew/src/Game.Core/Entities/Actor.cs), [RoguePlayer.cs](file:///d:/project/projectOOPnew/src/Game.Core/Entities/RoguePlayer.cs). Khi bạn cài đặt các lớp vật phẩm (`Item.cs`, `Potion.cs`), bạn có thể gọi thẳng phương thức `target.Heal(amount)` hoặc tác động qua `IDamageable` mà không cần quan tâm chi tiết bên trong.
- **Hạn cần khớp:** Mốc M1.

### [2026-11-24][Đình Huy] Hoàn thiện GameEventBus và sự kiện EnemyKilledEvent
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã hoàn thành [IGameEventBus.cs](file:///d:/project/projectOOPnew/src/Game.Core/Contracts/IGameEventBus.cs), [GameEventBus.cs](file:///d:/project/projectOOPnew/src/Game.Core/Events/GameEventBus.cs) và [EnemyKilledEvent.cs](file:///d:/project/projectOOPnew/src/Game.Core/Events/EnemyKilledEvent.cs). Khi quái vật chết, `Enemy` sẽ tự động phát sự kiện này mang theo `EnemyId`, `EnemyType`, `Position` và `ExperienceReward`. Bạn có thể cho lớp `LootRoller` đăng ký lắng nghe sự kiện `EnemyKilledEvent` trên bus để thả đồ nhé!
- **Hạn cần khớp:** Mốc M1.

### [2026-11-25][Đình Huy] Hoàn thiện Swept AABB, Bresenham LOS và ActorStateMachine
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã hoàn tất bộ 3 thuật toán TV1 ([Pathfinder.cs](file:///d:/project/projectOOPnew/src/Game.Core/AI/Pathfinder.cs) đã sửa dùng `MinHeap` tương thích `netstandard2.1`, [CollisionDetector.cs](file:///d:/project/projectOOPnew/src/Game.Core/Physics/CollisionDetector.cs) dùng ô `1x1` `[x, x+1]`, [LineOfSight.cs](file:///d:/project/projectOOPnew/src/Game.Core/Physics/LineOfSight.cs)) và máy trạng thái [ActorStateMachine.cs](file:///d:/project/projectOOPnew/src/Game.Core/State/ActorStateMachine.cs). Lưu ý cho `Floor : ITileQuery`: tường đặc cần trả `IsWalkable = false` & `IsOpaque = true`, hố sâu/nước điền đúng `IsOpaque = false` để quái nhìn qua được.
- **Hạn cần khớp:** Mốc M2.

### [2026-11-26][Đình Huy] Hoàn thiện ReactionTriggeredEvent & CombatResolver cho tích hợp World/FX
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã hoàn tất 7/7 kiểu AI và lõi chiến đấu (`CombatResolver.cs`, `StatusEffect.cs`, `ReactionResolver.cs`). Hệ thống phản ứng nguyên tố sẽ bắn [ReactionTriggeredEvent.cs](file:///d:/project/projectOOPnew/src/Game.Core/Combat/ReactionTriggeredEvent.cs) lên `GameEventBus`: đặc biệt với `Solidify` (tạm biến `Lava` thành `Basalt` trong `5.0s`), `Extinguish` (khói `2.0s`), và `Electrocute` (danh sách `AffectedTiles` cụm nước), phân hệ World/FX của bạn chỉ cần subscribe sự kiện này là tích hợp đồng bộ được ngay.
- **Hạn cần khớp:** Mốc M2–M3.


### [2026-11-29][Đình Huy] Chốt chính thức hệ sinh thái Assets 2x2 (LOCKED) bàn giao tích hợp M3
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Đã kiểm toán và khóa (`LOCKED`) toàn bộ bộ tài nguyên `2x2` tại [ASSET_MASTER_MANIFEST.json](file:///d:/project/projectOOPnew/assets_src/ASSET_MASTER_MANIFEST.json) kèm checksum SHA-256 (`598` sheets / `4.441` frames Thực thể-VFX, `736` PNGs Môi trường-Props-Biome, `106` entries Voxel base, `25` Raven `32x32`, `29` Audio CC0, `1` Font tiếng Việt `VT323-Regular.ttf`, `0` `non_2x2`, `0` frame đơ). Phân hệ World/UI (`TilemapView`, Shop, Inventory, `AudioManager`) nạp trực tiếp từ `_staging_environment_2x2/` (`blob47` + `6` gói Biome), `voxel-dungeon-pack-full/ui/`, `raven_curated_map.json`, `_audio_cc0/` và `_fonts_ofl/` mà không đụng bất kỳ file gốc hay `src/Game.Core/`.
- **Hạn cần khớp:** Mốc M3.


### [2026-11-29][Đình Huy] Hoàn tất 100% M2 Core TV1 (GameLoop 60Hz, RuleEngine, Boss/Mimic) & ISpriteFrameProvider
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Đã hoàn thiện trọn bộ phần M2 Core của TV1: [IInputProvider.cs](file:///d:/project/projectOOPnew/src/Game.Core/Contracts/IInputProvider.cs), [BossEnemy.cs](file:///d:/project/projectOOPnew/src/Game.Core/Entities/BossEnemy.cs), [MimicEnemy.cs](file:///d:/project/projectOOPnew/src/Game.Core/Entities/MimicEnemy.cs), [RuleEngine.cs](file:///d:/project/projectOOPnew/src/Game.Core/Loop/RuleEngine.cs), [GameLoop.cs](file:///d:/project/projectOOPnew/src/Game.Core/Loop/GameLoop.cs), `PlayerCommands.cs`, và mở M3 bằng [ISpriteFrameProvider.cs](file:///d:/project/projectOOPnew/src/Game.Presentation/CombatViews/ISpriteFrameProvider.cs) (`128/128` test cases NUnit PASS). Khi xong phần `Floor : ITileQuery`, bạn chỉ cần tiêm `Floor` và `UnityInputAdapter` vào `GameLoop` qua `GameBootstrap` là chạy trọn vẹn Fixed Timestep 60Hz. Lưu ý `GameLoop` có bắn `RunEndedEvent` (`IsVictory`, `FinalScore`, ...) lên `GameEventBus` để bên `HighScoreBoard`/`ScreenManager` bắt trực tiếp!
- **Hạn cần khớp:** Mốc M3.

### [2026-12-01][Đình Huy] Xác nhận tích hợp sạch phân hệ World (PR #1 & #2) & Hoàn thiện M3 Presentation
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã đồng bộ PR #1 (`TileKind`, `RoomNode`, `Floor : ITileQuery`) và PR #2 (`BspNode`, `DungeonGenerator`, `Blob47Autotiler`) từ `origin/main` về `feat/tv1-core-combat-ai` với `0` xung đột. Toàn bộ `WorldCombatIntegrationTests` (A*, Bresenham LOS, Swept AABB, ChaseAI, GameLoop 60Hz chạy trực tiếp trên `Floor` sinh bởi `DungeonGenerator`) đã PASS (`158/158` tổng suite). Mình cũng hoàn tất các adapter M3 (`PlayerInputAdapter`, `ActorView`, `CombatHudView`, `AtlasAnimationBuilder`) và sẽ mở PR gộp vào `main`. Bước kế tiếp bạn tập trung cài đặt `Items/Inventory/LootRoller` (nghe `EnemyKilledEvent`), `JsonSaveStorage` (`Game.Infrastructure`) và `TilemapView` nhé!
- **Hạn cần khớp:** Mốc M4.

### [2026-12-02][Đình Huy] Hoàn thiện `ObjectPool<T>`, `FxPlayer`, `GameBootstrap.Combat.cs` & Xác minh LSP với `WeaponDecorator` (PR #3)
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã kiểm chứng Cross-Module LSP giữa `Weapon` / `FireEnchantment` / `FrostEnchantment` / `SharpnessEnchantment` / `WeaponAttackExecutor` (PR #3 của bạn) với `CombatResolver` & `StatusEffectManager` của mình trong `WeaponCombatLspIntegrationTests` (chuỗi Frost → Freeze → Blunt Shatter 2.5x PASS hoàn toàn, tổng **`186/186` PASS**). Đồng thời mình đã tạo `partial class GameBootstrap` phần TV1 tại [GameBootstrap.Combat.cs](file:///d:/project/projectOOPnew/src/Game.Presentation/Bootstrap/GameBootstrap.Combat.cs) và [ObjectPool.cs](file:///d:/project/projectOOPnew/src/Game.Core/Loop/ObjectPool.cs) — bạn có thể tạo `GameBootstrap.World.cs` cùng namespace `Game.Presentation.Bootstrap` để nối `DungeonGenerator`, `TilemapView`, `JsonSaveStorage` và `ScreenManager` mà không xung đột file nhé!
- **Hạn cần khớp:** Mốc M5–M6.

### [2026-12-03][Đình Huy] Hoàn thiện P5 QA (Traceability Matrix, Bug Log, 6 Regression Tests, Mutation 3/3) & Unity 6 Bridge
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã hoàn tất phần P5 QA của TV1: [traceability_matrix.md](file:///d:/project/projectOOPnew/docs/test/traceability_matrix.md), [bug_log.md](file:///d:/project/projectOOPnew/docs/test/bug_log.md) (`BUG-01..BUG-06` khóa bằng `CombatPhysicsRegressionTests` + Mutation Check thật `3/3` KILLED) và cầu nối Unity 6 ([DungeonRunController.cs](file:///d:/project/projectOOPnew/src/Game.Presentation/UnityBridge/DungeonRunController.cs), [AtlasAnimationImporter.cs](file:///d:/project/projectOOPnew/src/Game.Presentation/UnityBridge/AtlasAnimationImporter.cs)), đạt **`194/194` PASS**. Khi bạn xong `LootFactory`, `JsonSaveStorage`, `TilemapView` và `GameBootstrap.World.cs`, chỉ cần điền thêm hàng `S-01..S-02` và `BUG-07..08` là đủ hồ sơ P5 để build Clean-room!
- **Hạn cần khớp:** Phase P5.

### [2026-12-04][Đình Huy] Xác nhận hợp nhất sạch TV2 PR #6–#8 (`LootFactory`, `ShopSystem`, `SaveManager`, `FloorReactionListener`, 10-PCU JSON)
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã merge `origin/main` (`93c4b84`) vào `feat/tv1-p5-qa-unity-bridge` với **`0` xung đột** và thêm [FullRunEventPipelineIntegrationTests.cs](file:///d:/project/projectOOPnew/tests/Game.Core.Tests/Integration/FullRunEventPipelineIntegrationTests.cs) kiểm chứng cả 3 cầu nối Observer TV1↔TV2 (`EnemyKilledEvent` → `LootDirector`, `RunEndedEvent` → `HighScoreRunListener`, `ReactionTriggeredEvent.Solidify` → `FloorReactionListener`). Toàn bộ **`220/220` NUnit PASS**, Core Purity **`0/80`**, Code Smells **`0/93`**. Bước kế tiếp chỉ còn mở/merge PR #9, ghép UI `ScreenManager` + đóng gói Clean-room `.exe x64` và viết Báo cáo PDF cuối kỳ!
- **Hạn cần khớp:** Phase P5–P6.

### [2026-12-05][Đình Huy] Nối trọn bộ `ScreenManager` (PR #10), Shop, Inventory, Loot, Boss & Save/Load lên Giao diện Unity 6
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã đồng bộ PR #10 (`8188a08`) và không sửa bất kỳ file sở hữu nào của bạn. Đã tạo [DungeonUiOverlay.cs](file:///d:/project/projectOOPnew/src/Game.Presentation/UnityBridge/DungeonUiOverlay.cs) và nâng cấp [DungeonRunController.cs](file:///d:/project/projectOOPnew/src/Game.Presentation/UnityBridge/DungeonRunController.cs) để nối toàn bộ 9 màn hình `ScreenManager`, `ContentCatalogLoader` (`Assets/StreamingAssets/Data/`), `LootDirector`, `Inventory`, `ShopSystem`, `WeaponAttackExecutor`, `BossEnemy` 3 pha, `SaveManager` và `HighScoreTracker` thành bản chơi thật trong Unity 6 (`0 Errors / 0 Warnings`, **`224/224` NUnit PASS**, Purity `0/80`, Smells `0/97`). Bước tiếp theo chỉ còn mở Unity Editor playtest thực tế, xuất bản Clean-room `.exe x64` và viết báo cáo PDF!
- **Hạn cần khớp:** Phase P5.

### [2026-12-06][Đình Huy] Hợp nhất sạch PR #11 (`TilemapView`, `AudioManager`, `GameBootstrap.World`), hoàn thiện Assets 4-dir & `CREDITS.md`
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã merge sạch PR #11 (`89e0660`) vào `feat/tv1-unity-full-ui-loop` với `0` xung đột; cả 2 mảnh `partial class GameBootstrap` (`Combat` + `World`) khớp hoàn hảo, đạt **`227/227` NUnit PASS**, Unity 6 Compile `0 Errors/0 Warnings`, Purity `0/80`, Smells `0/101`, `70` commits. Đã hoàn thiện thêm trọn bộ sprite 4 hướng × full-action (`18` Hero + `120` Enemy/Boss + Merchant 4 hướng animated + 6 Loot + 2 VFX + 3 UI BGs), `DirectionalSpriteBank.cs`, `CREDITS.md` và cập nhật `README.md`. Còn lại cùng nhau xuất bản Clean-room `.exe x64`, quay Video Demo 3–5p, soạn Báo cáo PDF 6 chương và diễn tập `/grill-me`!
- **Hạn cần khớp:** Phase P5 (Hoàn tất đóng gói & Bảo vệ).

### [2026-12-07][Đình Huy] Xác nhận hợp nhất sạch PR #12 (`237/237` PASS) & sẵn sàng PR #13 lên `main`
- **Gửi tới:** Nguyễn Công Huy (TV2)
- **Nội dung:** Mình đã merge sạch PR #12 (`54177d4` — `Tv1TestDoubles`, 6 TV2 regression tests, `FileSaveStorageIntegrationTests`) vào `feat/tv1-unity-full-ui-loop` với `0` xung đột. Toàn bộ **`237/237` NUnit PASS** (`214` Core + `23` Presentation), Unity 6 Compile `0 Errors/0 Warnings`, Purity `0/80`, Smells `0/101`. Mình sẽ gộp nhánh `feat/tv1-unity-full-ui-loop` (PR #13) lên `main` để khóa 100% mã nguồn trước khi đóng gói Clean-room `.exe x64`!
- **Hạn cần khớp:** Phase P5.
