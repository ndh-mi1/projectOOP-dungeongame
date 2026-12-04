# MA TRẬN TRUY VẾT KIỂM THỬ HAI CHIỀU (TRACEABILITY MATRIX — W5.1)
<!-- Cập nhật: 2026-12-03 | Sở hữu: Nguyễn Đình Huy (TV1) & Nguyễn Công Huy (TV2) -->
<!-- Tiêu chuẩn: Bước 05 PDF v2026 & Tiêu chí 5.1–5.3 Checklist K69 -->

## 1. TỔNG QUAN PHỦ KIỂM THỬ THỰC TẾ (`2026-12-03`)
- **Tổng số ca kiểm thử tự động NUnit:** **`220/220` PASS** (`207` Core + World + Items + Storage + Shop + Integration + Regression; `13` Presentation Adapters + FxPlayer + GameBootstrap + UnityBridge).
- **Tính thuần khiết `Game.Core`:** `0` dòng `using UnityEngine` / `UnityEditor` (`80` tệp).
- **Mùi code (`check-code-smells.ps1`):** `0` lỗi, `0` cảnh báo (`93` tệp).

---

## 2. MA TRẬN TRUY VẾT LUẬT CHƠI ($R\text{-}xx$) ↔ MÃ NGUỒN ↔ CA KIỂM THỬ ($TC$)

| Luật / Tiêu chí | Mô tả bất biến (Invariant) | Lớp / Hàm C# thực thi | Bộ kiểm thử NUnit (AAA / EP / BVA) | Phân hệ | Trạng thái |
| :---: | :--- | :--- | :--- | :---: | :---: |
| **R-01** | Sát thương thực $Dmg = \max(1, Dmg_{raw} - Armor)$ khi $Dmg_{raw} > 0$ | `CombatResolver.CalculateDamage` | `CombatResolverTests`, `CombatPhysicsRegressionTests.BUG06_*` | TV1 | **PASS** |
| **R-02** | Bất tử tạm thời i-frames `0.3s` khi lướt / vừa trúng đòn | `Actor.TriggerInvulnerability`, `HurtState`, `DashCommand` | `ActorStateMachineTests`, `PlayerCommandTests`, `WeaponCombatLspIntegrationTests` | TV1 | **PASS** |
| **R-03** | Sinh lực $HP \in [0, Max]$, chết không được hồi máu hay tấn công | `Health.Damage`, `Health.Heal`, `DeadState` | `HealthTests`, `ActorTests`, `CombatPhysicsRegressionTests.BUG02_*` | TV1 | **PASS** |
| **R-04** | Tài nguyên Mana & thăng cấp EXP tự động | `RoguePlayer.ConsumeMana`, `GainExperience` | `RoguePlayerTests` | TV1 | **PASS** |
| **R-05** | Tìm đường ngắn nhất trên lưới 2D qua `ITileQuery` | `Pathfinder.FindPath` (A* + MinHeap) | `PathfinderTests`, `WorldCombatIntegrationTests` | TV1↔TV2 | **PASS** |
| **R-06** | Kiểm tra tầm nhìn xuyên ô trong suốt, chặn bởi tường đặc | `LineOfSight.HasLineOfSight` (Bresenham) | `LineOfSightTests`, `WorldCombatIntegrationTests` | TV1↔TV2 | **PASS** |
| **R-07** | Va chạm Swept AABB chống xuyên tường (tunneling) & trượt góc | `CollisionDetector.ResolveTileMovement`, `MoveCommand`, `DashCommand` | `CollisionDetectorTests`, `WorldCombatIntegrationTests`, `CombatPhysicsRegressionTests.BUG01_*` | TV1↔TV2 | **PASS** |
| **R-08** | Rơi hố (PitFall) gây sát thương & đẩy hồi vị trí an toàn | `RuleEngine.EvaluatePitFall` | `RuleEngineTests` | TV1 | **PASS** |
| **R-09** | Bẫy gai (SpikeTrap) chu kỳ `3.0s` | `RuleEngine.IsSpikeTrapActive` | `RuleEngineTests` | TV1 | **PASS** |
| **R-10** | Xác định sạch phòng (RoomCleared) & mở khóa cửa | `RuleEngine.IsRoomCleared`, `RoomNode` | `RuleEngineTests`, `FloorTests` | TV1↔TV2 | **PASS** |
| **R-11..R-15** | 5 Phản ứng nguyên tố (`Extinguish`, `Electrocute`, `Shatter 2.5x`, `Combustion`, `Solidify`) & Hiệu ứng trạng thái | `ReactionResolver`, `StatusEffectManager`, `CombatResolver` | `StatusAndReactionTests`, `WeaponCombatLspIntegrationTests` | TV1↔TV2 | **PASS** |
| **R-16** | 7 Chiến thuật AI + Boss 3 pha (`60%`/`30%`, enrage `1.5x` một lần) + Mimic rương giả | `ChaseAI`, `PatrolAI`, `KiteAI`, `FlitAI`, `AmbushAI`, `ChargeAI`, `SlamAI`, `BossEnemy`, `MimicEnemy` | `ChaseAITests`, `PatrolAITests`, `KiteAITests`, `AdditionalAITests`, `BossAndMimicEnemyTests`, `BUG03_*` | TV1 | **PASS** |
| **R-17..R-19** | Điểm chạy (RunScore), Thua (GameOver), Thắng (Victory đủ 3 Mảnh Pha Lê), Guard `Paused` | `RuleEngine`, `GameLoop.Step`, `GameLoop.TryTriggerVictory` | `RuleEngineTests`, `GameLoopTests`, `CombatPhysicsRegressionTests.BUG04_*` | TV1 | **PASS** |
| **W-01..W-03** | Sinh tầng BSP + MST Prim + BFS liên thông 100% + Blob47 Autotiler + Flyweight `TileKind` | `DungeonGenerator`, `BspNode`, `Floor`, `Blob47Autotiler`, `TileKind` | `FloorTests`, `DungeonGeneratorTests`, `WorldCombatIntegrationTests` | TV2↔TV1 | **PASS** |
| **I-01..I-03** | Kho đồ, Trang bị & Cường hóa vũ khí động bằng Decorator (`Fire`, `Frost`, `Poison`, `Sharp`) bảo toàn LSP | `Inventory`, `Weapon`, `WeaponDecorator`, `Enchantments`, `WeaponAttackExecutor` | `InventoryTests`, `WeaponDecoratorTests`, `WeaponCombatLspIntegrationTests` | TV2↔TV1 | **PASS** |
| **P-01..P-03** | Zero GC Spike `ObjectPool<T>`, EventBus Observer `Dispose()` chống leak, Adapter Presentation mỏng | `ObjectPool<T>`, `GameEventBus`, `ActorView`, `PlayerInputAdapter`, `CombatHudView`, `FxPlayer`, `AtlasAnimationBuilder`, `GameBootstrap` | `ObjectPoolTests`, `GameEventBusTests`, `PresentationAdaptersTests`, `FxPlayerAndBootstrapTests`, `BUG05_*` | TV1 | **PASS** |
| **S-01..S-02** | Save/Load JSON Round-trip, `HighScoreBoard`, `LootFactory`, `ShopSystem`, `Wallet`, `10-PCU JSON` (`levels.json`, `balancing.json`) & `FloorReactionListener` | `SaveManager`, `FileSaveStorage`, `HighScoreRunListener`, `LootFactory`, `LootDirector`, `ShopSystem`, `ContentCatalog`, `FloorReactionListener` | `SaveManagerTests`, `LootTests`, `ShopAndCatalogTests`, `FullRunEventPipelineIntegrationTests` | TV2↔TV1 | **PASS** |
