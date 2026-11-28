using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Loop;

namespace Game.Core.Tests.Fakes
{
    /// <summary>
    /// Fake InputProvider sử dụng hàng đợi FIFO tất định phục vụ kiểm thử GameLoop không cần Unity Input (AAA).
    /// </summary>
    public sealed class FakeInputProvider : IInputProvider
    {
        private readonly Queue<IPlayerCommand> _commands = new Queue<IPlayerCommand>();

        public int PendingCount => _commands.Count;

        public void Enqueue(IPlayerCommand command)
        {
            _commands.Enqueue(command);
        }

        public IPlayerCommand PollCommand()
        {
            return _commands.Count > 0 ? _commands.Dequeue() : null;
        }
    }
}
