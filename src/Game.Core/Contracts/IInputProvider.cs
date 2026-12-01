using Game.Core.Loop;

namespace Game.Core.Contracts
{
    /// <summary>
    /// Hợp đồng trừu tượng cung cấp tín hiệu điều khiển dưới dạng Command (DIP).
    /// Tách rời hoàn toàn thiết bị nhập liệu vật lý (Unity Input) khỏi tầng Game.Core để có thể test headless.
    /// </summary>
    public interface IInputProvider
    {
        /// <summary>
        /// Thu nhận lệnh hành động kế tiếp của người chơi trong chu kỳ Tick; trả về null nếu không có thao tác.
        /// </summary>
        IPlayerCommand PollCommand();
    }
}
