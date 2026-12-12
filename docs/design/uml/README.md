# Sơ đồ UML (PlantUML) — Crystal Depths

Bộ **5 sơ đồ UML chuẩn Checklist K69 (Tiêu chí 4.1 & 4.2)**, được đồng bộ 1-1 trực tiếp từ mã nguồn C# thực tế (`src/Game.Core/`, `src/Game.Infrastructure/`, `src/Game.Presentation/`), **0 lớp ma**:

| STT | Tệp PlantUML | Loại sơ đồ | Nội dung & Minh chứng Checklist |
| :---: | :--- | :--- | :--- |
| 1 | `01_class_diagram_full.puml` | **Class Diagram tổng** | ≥30 lớp/interface thực chất TV1 + TV2, đủ **6 quan hệ UML** (`Inheritance`, `Realization`, `Composition`, `Aggregation`, `Association`, `Dependency`) & 7 GoF Patterns (Tiêu chí **4.1**). |
| 2 | `02_state_actor_fsm.puml` | **State Machine (TV1)** | `ActorStateMachine` (6 trạng thái) + Guard chặn `Stunned` & `DeadState.IsTerminal` (Tiêu chí **4.2**). |
| 3 | `03_state_room_and_lifecycle.puml` | **State Machine (TV2)** | `RoomNode` (`Locked → Active [LockedDoor] → Cleared [Door]`) & Guard vòng đời `ScreenManager` (`Pause -/-> GameOver`) (Tiêu chí **4.2**). |
| 4 | `04_sequence_fixed_tick.puml` | **Sequence (TV1)** | Chuỗi lời gọi 1 khung hình cố định 60Hz `GameLoop.Step()` qua `ITileQuery` & `CollisionDetector` (Tiêu chí **4.2**). |
| 5 | `05_sequence_cross_module_tv1_tv2.puml` | **Sequence Xuyên phân hệ TV1↔TV2** | Chuỗi `WeaponAttackExecutor` (TV2) → `CombatResolver`/`Enemy` (TV1) → `IGameEventBus` → `RoomEncounterDirector` + `LootDirector` + `AchievementTracker` + `AudioManager` (TV2) (Tiêu chí **4.2 & 4.4**). |

## Cách xuất ảnh PNG/SVG đưa vào Báo cáo & Slide
- **Cách 1 (VS Code):** Cài extension *PlantUML* (`jebbs.plantuml`) → mở từng file `.puml` → nhấn `Alt + D` để xem trước hoặc `Ctrl + Shift + P` → `PlantUML: Export Current Diagram`.
- **Cách 2 (Online không cần cài):** Mở [https://www.plantuml.com/plantuml/uml](https://www.plantuml.com/plantuml/uml) → dán nội dung file `.puml` → tải ảnh `.svg`/`.png` sắc nét.
