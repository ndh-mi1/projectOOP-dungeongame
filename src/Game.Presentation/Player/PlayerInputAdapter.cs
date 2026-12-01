using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Loop;

namespace Game.Presentation.Player
{
    /// <summary>
    /// Thin input adapter implementing <see cref="IInputProvider"/> (DIP).
    /// Translates raw directional axes and discrete action triggers into <see cref="IPlayerCommand"/>
    /// instances for <see cref="GameLoop"/> without embedding any gameplay rules.
    /// </summary>
    public sealed class PlayerInputAdapter : IInputProvider
    {
        private const float DeadZoneThreshold = 0.05f;
        private const float DefaultFacingX = 0.0f;
        private const float DefaultFacingY = -1.0f;

        private readonly Queue<IPlayerCommand> _actionQueue = new Queue<IPlayerCommand>();

        private float _moveX;
        private float _moveY;
        private float _lastFacingX = DefaultFacingX;
        private float _lastFacingY = DefaultFacingY;

        public float MoveX => _moveX;
        public float MoveY => _moveY;
        public float LastFacingX => _lastFacingX;
        public float LastFacingY => _lastFacingY;
        public int QueuedActionCount => _actionQueue.Count;

        /// <summary>
        /// Updates the continuous movement axis vector from the presentation input layer.
        /// </summary>
        public void SetMoveInput(float horizontal, float vertical)
        {
            bool isDeadZone = (horizontal * horizontal) + (vertical * vertical) < (DeadZoneThreshold * DeadZoneThreshold);
            if (isDeadZone)
            {
                _moveX = 0.0f;
                _moveY = 0.0f;
                return;
            }

            _moveX = horizontal;
            _moveY = vertical;
            _lastFacingX = horizontal;
            _lastFacingY = vertical;
        }

        /// <summary>
        /// Queues a discrete attack command to be consumed on the next fixed tick.
        /// </summary>
        public void QueueAttack()
        {
            _actionQueue.Enqueue(new AttackCommand());
        }

        /// <summary>
        /// Queues a dash command along the current movement vector (or last facing direction if stationary).
        /// </summary>
        public void QueueDash()
        {
            float dashX = HasMovementInput ? _moveX : _lastFacingX;
            float dashY = HasMovementInput ? _moveY : _lastFacingY;
            _actionQueue.Enqueue(new DashCommand(dashX, dashY));
        }

        /// <summary>
        /// Queues a custom <see cref="IPlayerCommand"/> directly (supports OCP for future skills/items).
        /// </summary>
        public void EnqueueCommand(IPlayerCommand command)
        {
            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

            _actionQueue.Enqueue(command);
        }

        /// <summary>
        /// Clears all buffered actions and resets movement axes (e.g. on pause or scene reset).
        /// </summary>
        public void Clear()
        {
            _actionQueue.Clear();
            _moveX = 0.0f;
            _moveY = 0.0f;
        }

        /// <inheritdoc />
        public IPlayerCommand PollCommand()
        {
            if (_actionQueue.Count > 0)
            {
                return _actionQueue.Dequeue();
            }

            if (HasMovementInput)
            {
                return new MoveCommand(_moveX, _moveY);
            }

            return null;
        }

        private bool HasMovementInput =>
            (_moveX * _moveX) + (_moveY * _moveY) >= (DeadZoneThreshold * DeadZoneThreshold);
    }
}
