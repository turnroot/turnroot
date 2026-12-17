using System;
using System.Collections.Generic;
using Turnroot.Utilities;

namespace Turnroot.Gameplay.Brain.Events
{
    /// <summary>
    /// An event bus that invokes handlers synchronously in registration order.
    /// </summary>
    public class EventBus
    {
        // Handler lists indexed by event type (each value is a List<Action<T>>)
        private readonly Dictionary<Type, object> _handlers = new();

        // Lock for thread safety during handler modification
        private readonly object _lock = new();

        #region Subscription Management

        /// <summary>
        /// Subscribe to an event type.
        /// </summary>
        /// <typeparam name="T">The type of event to subscribe to.</typeparam>
        /// <param name="handler">The handler to invoke when the event is published.</param>
        public void Subscribe<T>(Action<T> handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            lock (_lock)
            {
                GetOrCreateHandlers<T>().Add(handler);
            }
        }

        /// <summary>
        /// Unsubscribe a handler from an event type.
        /// </summary>
        /// <typeparam name="T">The type of event to unsubscribe from.</typeparam>
        /// <param name="handler">The handler to remove.</param>
        /// <returns>True if the handler was found and removed, false otherwise.</returns>
        public bool Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null)
            {
                return false;
            }

            lock (_lock)
            {
                var type = typeof(T);
                if (
                    _handlers.TryGetValue(type, out var list)
                    && list is List<Action<T>> handlers
                )
                {
                    for (int i = handlers.Count - 1; i >= 0; i--)
                    {
                        if (handlers[i] == handler)
                        {
                            handlers.RemoveAt(i);
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Clears all subscriptions for all event types.
        /// </summary>
        public void ClearAllSubscriptions()
        {
            lock (_lock)
            {
                _handlers.Clear();
            }
        }

        #endregion

        #region Immediate Publishing

        /// <summary>
        /// Publishes an event immediately, invoking all handlers synchronously in registration order.
        /// Exceptions from individual handlers are logged and do not stop remaining handlers.
        /// </summary>
        /// <typeparam name="T">The type of event to publish.</typeparam>
        /// <param name="eventData">The event data to pass to handlers.</param>
        public void PublishImmediate<T>(T eventData)
        {
            Action<T>[] snapshot;

            lock (_lock)
            {
                var type = typeof(T);
                if (
                    !_handlers.TryGetValue(type, out var list)
                    || list is not List<Action<T>> handlers
                    || handlers.Count == 0
                )
                {
                    return;
                }
                snapshot = handlers.ToArray();
            }

            List<Exception> handlerExceptions = null;

            foreach (var handler in snapshot)
            {
                try
                {
                    handler(eventData);
                }
                catch (Exception ex)
                {
                    handlerExceptions ??= new List<Exception>();
                    handlerExceptions.Add(ex);
                    _ = OperationResult.Failure(
                        $"Exception in handler for {typeof(T).Name}: {ex.Message}"
                    );
                }
            }

            if (handlerExceptions != null && handlerExceptions.Count > 0)
            {
                $"[EventBus] {handlerExceptions.Count} exception(s) occurred during event {typeof(T).Name} processing.".LogWarning();
            }
        }

        /// <summary>
        /// Publishes an event immediately. Alias for PublishImmediate.
        /// </summary>
        public void Publish<T>(T eventData) => PublishImmediate(eventData);

        #endregion

        #region Private Helpers

        private List<Action<T>> GetOrCreateHandlers<T>()
        {
            var type = typeof(T);
            if (!_handlers.TryGetValue(type, out var list))
            {
                list = new List<Action<T>>();
                _handlers[type] = list;
            }
            return (List<Action<T>>)list;
        }

        #endregion
    }
}

