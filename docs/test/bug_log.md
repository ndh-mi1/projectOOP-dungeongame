# NHẬT KÝ LỖI, HỒI QUY & KIỂM ĐỊNH ĐỘT BIẾN (BUG LOG & MUTATION CHECK — W5.4–W5.6)
<!-- Cập nhật: 2026-12-03 | Sở hữu: Nguyễn Đình Huy (TV1) & Nguyễn Công Huy (TV2) -->
<!-- Tiêu chuẩn: Bước 05 PDF v2026 & Tiêu chí 5.2–5.3 Checklist K69 -->

## 1. BẢNG BUG LOG CHUẨN 6 CỘT & KHÓA HỒI QUY (REGRESSION TESTS)

| Mã lỗi | Mô tả triệu chứng & Bối cảnh tái hiện | Nguyên nhân gốc (Root Cause) | Biện pháp khắc phục (Fix) | Ca kiểm thử hồi quy khóa lỗi | Trạng thái |
| :---: | :--- | :--- | :--- | :--- | :---: |
| **BUG-01** | Nhân vật lướt tốc độ cao (`DashCommand` 3x) có nguy cơ xuyên qua tường mỏng dày `1` ô (`x = 5`). | Bước dịch chuyển rời rạc vượt qua độ dày ô tường nếu không quét Swept AABB theo thời gian `[0, 1]`. | Chuẩn hóa `PlayerSweptMovementHelper.TryMoveSwept` gọi `CollisionDetector.ResolveTileMovement` cho cả `MoveCommand` & `DashCommand`. | `CombatPhysicsRegressionTests.BUG01_HighVelocityDash_DoesNotTunnelThroughSingleTileWall` | **FIXED & LOCKED** |
| **BUG-02** | Thực thể đã tử trận (`IsDead == true`) vẫn nhận lệnh hồi máu hoặc chuyển sang `AttackState`. | Thiếu kiểm tra Guard trạng thái kết thúc `IsTerminal` trên FSM và thiếu chặn `Heal` khi `IsDead`. | Khóa cứng `DeadState.IsTerminal = true` trên `ActorStateMachine` và guard `if (IsDead) return;` trong `Health.Heal` / `Actor.Heal`. | `CombatPhysicsRegressionTests.BUG02_DeadActor_CannotBeHealedOrPerformAttack` | **FIXED & LOCKED** |
| **BUG-03** | Boss pha 3 (`HP <= 30%`) bị nhân tốc độ `1.5x` lặp lại nhiều lần mỗi khi chịu thêm đòn đánh. | Chưa có cờ trạng thái `_isEnraged` ngăn kích hoạt lại nhánh tăng tốc pha 3. | Thêm cờ `_isEnraged` trong `BossEnemy`, chỉ áp dụng `BaseSpeed *= _enrageSpeedMultiplier` đúng 1 lần duy nhất. | `CombatPhysicsRegressionTests.BUG03_BossEnrageSpeedMultiplier_AppliesExactlyOnceAtPhase3` | **FIXED & LOCKED** |
| **BUG-04** | Khi game đang ở trạng thái `Paused`, lời gọi `Step()` hoặc `TryTriggerVictory()` vẫn làm thay đổi trạng thái lượt chơi. | Thiếu Guard kiểm tra `LifecycleState == GameLifecycleState.Playing` ở các hàm chuyển pha. | Bổ sung Guard `LifecycleState != GameLifecycleState.Playing` tại đầu `GameLoop.Step` và `GameLoop.TryTriggerVictory`. | `CombatPhysicsRegressionTests.BUG04_GameLoop_PausedState_BlocksBothStepAndVictory` | **FIXED & LOCKED** |
| **BUG-05** | Sau nhiều lần restart hầm ngục dùng chung `GameEventBus`, bộ đếm tiêu diệt quái bị gọi lặp bởi các `GameLoop` cũ. | Quên hủy đăng ký Observer (`Unsubscribe`) khi vòng chơi trước kết thúc. | Triển khai `IDisposable` cho `GameLoop`, `CombatHudView`, `FxPlayer` để gọi `Unsubscribe` triệt để trong `Dispose()`. | `CombatPhysicsRegressionTests.BUG05_GameLoop_DisposedRun_DoesNotDoubleCountEnemyKillsAcrossRestarts` | **FIXED & LOCKED** |
| **BUG-06** | Khi giáp mục tiêu lớn hơn sát thương gốc (`Armor = 999 > Raw = 5`), sát thương thực bị tụt về `0` vi phạm Luật R-01. | Dùng `Math.Max(0, reduced)` thay vì `Math.Max(MinimumDamage, reduced)` khi `rawDamage > 0`. | Ép biên dưới `MinimumDamage = 1` trong `CombatResolver.CalculateDamage` cho mọi đòn có `rawDamage > 0`. | `CombatPhysicsRegressionTests.BUG06_CombatResolver_MinimumDamageIsAlwaysOne_WhenArmorExceedsRawDamage` | **FIXED & LOCKED** |
| **BUG-07** | Playtest trên Unity 6 phát hiện quái có thể đi đè/cắt góc lên ô tường trong khi nhân vật bị chặn cứng. | `Enemy.PerformAITurn()` gọi thẳng `Move()` thô và hướng về góc `(X, Y)` thay vì tâm ô `+0.5f` + thiếu quét `CollisionDetector.ResolveTileMovement`. | Nối `CollisionDetector.ResolveTileMovement` (Swept AABB `0.65x0.65`) và căn trục di chuyển về tâm ô trong `Enemy.PerformAITurn()`. | `CombatPhysicsRegressionTests.BUG07_EnemyPerformAITurn_UsesSweptAABB_AndNeverEntersWallTile` | **FIXED & LOCKED** |

*(Lưu ý: BUG-08 sẽ bổ sung sau khi TV2 hoàn tất Playtest chéo phần `JsonSaveStorage` ở P5).*

---

## 2. KẾT QUẢ KIỂM ĐỊNH ĐỘT BIẾN THỰC TẾ (MUTATION CHECK — W5.6, CHẠY NGÀY `2026-12-03`)

Mỗi điểm đột biến được tiêm trực tiếp vào mã nguồn `src/Game.Core/`, chạy NUnit test runner để xác nhận suite **bắt lỗi (FAIL đỏ)**, sau đó khôi phục sạch về mã gốc (`0` thay đổi dư):

| Mã đột biến | Vị trí tiêm lỗi | Biến đổi đột biến (Mutant) | Kết quả chạy NUnit thực tế | Thời gian | Trạng thái |
| :---: | :--- | :--- | :--- | :---: | :---: |
| **M1** | `Health.cs` (`Damage`) | Bỏ kẹp biên `Math.Max(0, Current - amount)` → `Current - amount` | **Failed: 1 / 12** (`HealthTests`) | `237 ms` | **KILLED (ĐẠT)** |
| **M2** | `CombatResolver.cs` (`CalculateDamage`) | Đổi `Math.Max(MinimumDamage, reduced)` → `Math.Max(0, reduced)` | **Failed: 2 / 13** (`CombatResolverTests` + `BUG06`) | `797 ms` | **KILLED (ĐẠT)** |
| **M3** | `CollisionDetector.cs` (`SweptAABB`) | Đảo toán tử `entryTime >= exitTime` → `entryTime <= exitTime` | **Failed: 7 / 17** (`CollisionDetectorTests` + `BUG01`) | `202 ms` | **KILLED (ĐẠT)** |

- **Điểm tiêu diệt đột biến (Mutation Score):** **`3/3` (100% KILLED)** — chứng minh bộ test không bị tautology và đủ nhạy cho bài kiểm tra **Live Fault-Injection** tại bàn chấm (Tiêu chí 5.3).
