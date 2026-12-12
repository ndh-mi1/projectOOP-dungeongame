# ẢNH CHỤP NGỮ CẢNH DỰ ÁN (PROJECT CONTEXT SNAPSHOT)
<!-- Cập nhật lần cuối: 2026-12-10 | Cập nhật bởi: TV1 (Đình Huy) | Sở hữu: Cả hai -->

## 1. VỊ TRÍ HIỆN TẠI (CURRENT STATUS)
- **Phase hiện tại:** P5 (Testing, QA, Soul Knight/Hades Combat Polish & Packaging — **3 Lớp Nhân Vật (`knight`, `mage`, `dark_knight`), 3 Boss Chính Khổng Lồ (`2.0×–2.2×`), 12 Loại Quái Phân Tầng, Khóa Phòng Soul Knight + Sương Mù 3 Lớp Bayer Dither, Hành Lang 2 Ô, Guard `-60%` / Perfect Parry `-90% +12 MP`, UI 9-Slice Tiếng Việt**) | **Trạng thái:** in_progress (**`243/243` NUnit PASS**: `220` Core + `23` Presentation; Unity 6 C# Compile `0 Errors / 0 Warnings`; `check-core-purity` `0/82`; `check-code-smells` `0/107`; `0` sửa đổi `src/Game.Core/`).
- **Mốc kiểm tra:** Hợp nhất sạch `feat/tv1-soulknight-rooms-bosses` → `main` & `dev`, sẵn sàng Build Windows x64 `.exe` bản cuối (Clean-room ≤ 3 phút) và bảo vệ MI4090.
- **Kế hoạch tổng thể:** Đã khóa (Locked). Mục tiêu: 10 PCUs, 28 lớp UML, 34 automated tests, 40 commits.

## 2. TÓM TẮT KIẾN TRÚC HỆ THỐNG (10 DÒNG)
1. Kiến trúc phân tầng cô lập: `Game.Core` (thuần C# CSDL logic), `Game.Presentation` (MonoBehaviour Views), `Game.Infrastructure` (Save/Audio).
2. Tầng Core hoàn toàn không chứa tham chiếu đồ họa (0 `using UnityEngine`), chạy độc lập EditMode.
3. Ranh giới module: Đình Huy (Combat, 7 AI, Swept AABB Physics) | Công Huy (BSP World Gen, Items, Save JSON, UI).
4. Khớp nối liên phân hệ độc quyền qua 2 hợp đồng C# trừu tượng: `ITileQuery` và `IGameEventBus`.
5. Mô hình thực thể: `Actor` $\rightarrow$ `RoguePlayer`, `Enemy`; Value Objects: `Health`, `GridPos`, `DamageInfo`.
6. GoF Patterns: Strategy (`IEnemyAI`, `IAttackPattern`), State (`ActorState`), Observer (`GameEventBus`), Decorator (`WeaponDecorator`), Factory Method (`LootFactory`).
7. Bổ trợ: Flyweight (`TileKind` chia sẻ 1 instance/loại ô), Command (`IPlayerCommand`).
8. Cấu hình & Chỉ số: Dữ liệu hóa 100% bằng JSON nạp từ `StreamingAssets/Data/`, ném ngoại lệ tùy biến khi hỏng file.
9. Đồ họa & UI: Rule cứng **đồng nhất style** (`voxel-dungeon-pack-full` lưới `2x2` chủ đạo + `raven-fantasy-icons` `32x32`); không ghép nhân vật/unit lệch nét từ TinyRPG/TinySwords/FreeChar/2DPixelV2; `_staging_hd/heroes/` thay đồng bộ sau.
10. Điểm khởi động duy nhất (Composition Root): `GameBootstrap.cs` viết theo cơ chế `partial class`.

## 3. LỆNH THỰC THI (BUILD / TEST COMMANDS)
- Kiểm tra tính thuần khiết Core: `powershell -File tools/check-core-purity.ps1`
- Quét các mẫu mùi code (Anti-patterns): `powershell -File tools/check-code-smells.ps1`
- Cập nhật tự động trạng thái máy: `powershell -File tools/update-state.ps1`
- Kiểm toán Git Blame & Commit: `powershell -File tools/git-audit.ps1`
- Đường dẫn Unity 6 Editor: `D:\Unity\Editor\6000.0.85f2\Editor\Unity.exe`
- Chạy Unit Test Unity EditMode CLI: `"D:\Unity\Editor\6000.0.85f2\Editor\Unity.exe" -batchmode -runTests -testPlatform EditMode -testResults results.xml -projectPath .`

## 4. 5 QUYẾT ĐỊNH THIẾT KẾ GẦN NHẤT (ADR)
1. [ADR-0001: Khởi tạo Hạ tầng Ngữ cảnh và Phân quyền Không Xung đột](file:///d:/project/projectOOPnew/docs/adr/0001-agent-workspace.md) (Trạng thái: Accepted).
2. [Quyết định chốt Scope 10 PCU](file:///d:/project/projectOOPnew/docs/plan/99_OPEN_QUESTIONS.md): Cam kết đủ 10 PCUs, 8 vật phẩm, 7 AI.
3. [Quyết định chuẩn hóa PPU 32](file:///d:/project/projectOOPnew/docs/ref/asset_coordination_guide.md): Cố định PPU 32 cho hướng phối 6 bộ asset lấy `voxel-dungeon-pack-full` làm chủ đạo; `_staging_hd/heroes/` giữ dự phòng thay thế sau.
4. [Quyết định giao tiếp phi kết nối](file:///d:/project/projectOOPnew/docs/plan/06_MODULE_DECOUPLING_GUIDE.md): Dùng `ITileQuery` & `IGameEventBus` để cô lập module Đình Huy & Công Huy.
5. [Quyết định tiền tố Git Commit](file:///d:/project/projectOOPnew/docs/plan/04_TEST_QA_GIT_PLAN.md): Bắt buộc dùng `[Đình Huy]:` và `[Công Huy]:`.

## 5. 3 RỦI RO ĐANG MỞ (OPEN RISKS)
- **R1 (Cấu trúc Unity Asmdef):** Cần đảm bảo file `Game.Core.asmdef` chặn sạch `UnityEngine` ngay từ commit đầu tiên.
- **R2 (YAML Merge Conflicts):** Cần tuân thủ không sửa chung file Scene/Prefab; chỉ sửa qua PR phân quyền.
- **R3 (Kỷ luật Git Blame):** Phải phân bố commit ngay từ Tuần 1, không dồn việc vào cuối kỳ.

## 6. VIỆC DANG DỞ (NEXT ACTIONS)
- Nhánh `feat/tv1-soulknight-rooms-bosses` đã hoàn thiện và hợp nhất vào `main` & `dev` (`243/243` NUnit PASS, `0` lỗi compile/purity/smells, `0` sửa đổi `src/Game.Core/`).
- 3 đầu mục cuối trước ngày bảo vệ: (1) Review cùng TV2 trước khi merge nhánh `origin/feat/tv2-world-inventory` (`0e3130e` — lưu ý kiểm tra việc xóa `BspNode.cs` & thêm `ProjectSettings/`); (2) Build bản Windows x64 `.exe` cuối cùng Clean-room ≤ 3 phút (W5.8); (3) Quay Video Demo 3–5 phút, hoàn thiện Báo cáo PDF 6 chương & diễn tập `/grill-me` (W5.9–W5.11).
