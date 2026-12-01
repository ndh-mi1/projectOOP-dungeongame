using Game.Core.Contracts;
using Game.Core.Entities;

namespace Game.Core.Loop
{
    /// <summary>
    /// Mẫu thiết kế Command cho thao tác điều khiển của người chơi (GoF Command Pattern).
    /// Tách biệt ý định điều khiển khỏi GameLoop và cho phép ghi nhật ký phát lại (UC10).
    /// </summary>
    public interface IPlayerCommand
    {
        bool Execute(RoguePlayer player, ITileQuery tileQuery, float deltaTime);
    }
}
