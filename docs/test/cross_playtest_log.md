# NHẬT KÝ PLAYTEST CHÉO TV1 ↔ TV2 (CROSS-PLAYTEST LOG — TIÊU CHÍ 5.2)
<!-- Cập nhật: 2026-12-12 | Sở hữu: Nguyễn Đình Huy (TV1) & Nguyễn Công Huy (TV2) -->
<!-- Yêu cầu Checklist 5.2: >= 15 ca Playtest chéo (TV1 kiểm thử phân hệ TV2 và ngược lại) -->

## 1. TỔNG QUAN
- **Tổng số ca Playtest chéo:** **`16` ca** (`8` ca TV1 kiểm thử TV2 + `8` ca TV2 kiểm thử TV1).
- **Môi trường kiểm thử:** Unity 6 (`6000.0.85f2`, scene `Assets/Scenes/DungeonRun.unity`) & Headless Integration Runner (`Game.Core.Tests` + `Game.Presentation.Tests`).
- **Kết quả:** `16/16` PASS sau khi khắc phục 2 lỗi thực tế phát hiện trong quá trình playtest (`BUG-07` và `BUG-14`).

---

## 2. PHẦN A — TV1 (ĐÌNH HUY) KIỂM THỬ CHÉO PHÂN HỆ TV2 (CÔNG HUY)

| Mã ca | Kịch bản kiểm thử thực tế | Kết quả mong đợi | Kết quả thực tế | Liên kết Bug / Test |
| :---: | :--- | :--- | :---: | :--- |
| **PT-01** | Sinh 5 tầng liên tiếp bằng `DungeonGenerator` với các seed khác nhau (`42`, `77`, `99`, `12345`, `20261201`) và cho `Pathfinder` tìm đường từ `StartPosition` → `ExitPosition`. | 100% phòng vuông đều, có lối thông tới phòng Boss, 0 tầng bị cô lập. | **PASS** | `WorldCombatIntegrationTests` |
| **PT-02** | Di chuyển nhân vật bước vào phòng chiến đấu có quái và thử đi ngược lại cửa hành lang. | Cửa quanh phòng tự khóa (`Door → LockedDoor`, `IsWalkable=false`), chặn cứng bằng Swept AABB. | **PASS** | `FogOfWarAndRoomEncounterTests` |
| **PT-03** | Tiêu diệt con quái cuối cùng trong phòng đang bị khóa. | `RoomEncounterDirector` mở cửa (`LockedDoor → Door`), bắn `RoomStateChangedEvent(Cleared)` và thả đồ qua `LootDirector`. | **PASS** | `FullRunEventPipelineIntegrationTests` |
| **PT-04** | Dùng kiếm bọc `FrostEnchantment` đánh đóng băng quái rồi đổi sang búa `Crystal Warhammer` (`IsBlunt=true`) đập. | Kích hoạt phản ứng **Shatter ×2.5** của `CombatResolver` (TV1) và gỡ hiệu ứng `Freeze`. | **PASS** | `WeaponCombatLspIntegrationTests` |
| **PT-05** | Mở `ShopScreen` khi túi đồ (`Inventory`) đã đầy 100% và bấm mua vật phẩm. | Giao dịch nguyên tử bị từ chối: không trừ `Wallet.Gold`, không giảm tồn kho `ShopOffer.Stock`. | **PASS** | `BUG-10` (FIXED) |
| **PT-06** | Lưu game giữa tầng 4 (`slot1`), tắt hoàn toàn ứng dụng, mở lại và chọn Continue. | Khôi phục 100% vị trí, HP/Mana, danh sách quái, trang bị + chuỗi Decorator, túi đồ, vàng và seed tầng. | **PASS** | `FileSaveStorageIntegrationTests` |
| **PT-07** | Cố tình làm hỏng tệp `save_slot1.json` (cắt cụt JSON / sửa `CurrentHealth = -10`) rồi nhấn Load. | `SaveManager.TryLoad` báo lỗi an toàn, **0 crash / 0 freeze**, vẫn quay lại Menu chính chơi ván mới được. | **PASS** | `BUG-11` (FIXED) |
| **PT-08** | Mở màn hình `Pause` rồi thử kích hoạt chuyển trực tiếp sang `GameOver` hoặc chỉnh âm lượng `AudioManager` rồi khởi động lại. | Guard chặn chuyển `Pause → GameOver`; cấu hình `Master/BGM/SFX` lưu bền vững trong `config.json`. | **PASS** | `ScreenManagerTests`, `WorldPresentationTests` |

---

## 3. PHẦN B — TV2 (CÔNG HUY) KIỂM THỬ CHÉO PHÂN HỆ TV1 (ĐÌNH HUY)

| Mã ca | Kịch bản kiểm thử thực tế | Kết quả mong đợi | Kết quả thực tế | Liên kết Bug / Test |
| :---: | :--- | :--- | :---: | :--- |
| **PT-09** | Chơi vượt liên tục từ Tầng 1 lên các tầng cao trên `DungeonRun.unity` để kiểm tra xuất hiện Boss tầng 3/6/8. | Phòng Boss xuất hiện đúng tầng 3, 6, 8 và có thanh máu Boss trên HUD. | **FAIL lần 1 → PASS** *(Phát hiện `BUG-14` tầng 25 chưa ra Boss; đã fix)* | `BUG-14` (FIXED) |
| **PT-10** | Nhấn `Left Shift` lướt (`DashCommand` 3x) thẳng vào bức tường mỏng dày 1 ô và góc vuông tường. | Nhân vật dừng sát mép tường, trượt dọc theo trục mở, **0 xuyên tường (tunneling)**. | **PASS** | `BUG-01` |
| **PT-11** | Dẫn dụ quái `Goblin` (`ChaseAI`) đi vòng qua tường góc nhọn và hành lang hẹp 2–3 ô. | Quái di chuyển mượt quanh tường, không cắt góc xuyên vào ô `Wall`. | **FAIL lần 1 → PASS** *(Phát hiện `BUG-07`; đã fix bằng Swept AABB)* | `BUG-07` (FIXED) |
| **PT-12** | Cho nhân vật nhận sát thương lớn hơn máu hiện tại (tử trận `DeadState`), sau đó bấm uống `HealthPotion` và bấm tấn công (`Space`). | `DeadState.IsTerminal` khóa cứng mọi hành động: không hồi sinh, không đánh tiếp, tự chuyển `GameOver`. | **PASS** | `BUG-02` |
| **PT-13** | Đánh Boss tụt xuống dưới 30% máu (Pha 3 Enrage) rồi tiếp tục đánh thêm 5 đòn liên tiếp. | Tốc độ Boss chỉ tăng 1.5x **đúng 1 lần**, không bị nhân cộng dồn sau mỗi đòn. | **PASS** | `BUG-03` |
| **PT-14** | Kích hoạt phản ứng `Solidify` (Băng + Dung nham) trên ô `Lava` rồi bước qua và đợi 5 giây. | `Lava` biến thành `Basalt` an toàn (`StepDamage = 0`) trong đúng `5.0s` rồi hoàn nguyên về `Lava`. | **PASS** | `FullRunEventPipelineIntegrationTests` |
| **PT-15** | Kích hoạt `Electrocute` trên cụm nước có nhiều quái đứng cùng lúc. | Lan sát thương điện và làm choáng (`StunnedState`) toàn bộ quái thuộc cụm nước liên thông. | **PASS** | `StatusAndReactionTests` |
| **PT-16** | Chơi hết ván (Victory / GameOver) → bấm Replay 3 lần liên tiếp trên cùng phiên chạy. | Dọn sạch thực thể 2 phân hệ, bộ đếm quái/điểm reset về 0, không bị nhân đôi sự kiện `EnemyKilledEvent`. | **PASS** | `BUG-05`, `GameLoopTests` |
