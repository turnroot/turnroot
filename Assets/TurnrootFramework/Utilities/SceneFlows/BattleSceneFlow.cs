using System.Collections.Generic;
using Turnroot.Gameplay.Brain;
using Turnroot.Gameplay.Maps;
using UnityEngine;
using UnityEngine.Events;

namespace Turnroot.Utilities.AbstractScripts
{
    /// <summary>
    /// Represents sub-states within a battle scene for managing player input and conversations.
    /// </summary>
    public enum MiniBattleState
    {
        // A conversation can interrupt at any point
        NoBattlePlayerInput,
        Conversation,
        EnableBattlePlayerInput,
    }

    /// <summary>
    /// Types of interrupts that can pause battle flow.
    /// </summary>
    public enum InterruptType
    {
        None,
        Conversation,
        // Future: Cutscene, EventTrigger, etc.
    }

    /// <summary>
    /// Data for a queued conversation interrupt.
    /// </summary>
    [System.Serializable]
    public class ConversationInterruptData
    {
        public string conversationId;
        public string startNodeId;
    }

    public class BattleSceneFlow : DynamicSceneFlow
    {
        // Once this reaches Combat.Battle, activate a mini state machine
        // that goes NoBattlePlayerInput -> EnableBattlePlayerInput -> NoBattlePlayerInput
        // Conversation can interrupt at any point
        public MiniBattleState CurrentMiniBattleState { get; private set; } =
            MiniBattleState.NoBattlePlayerInput;
        private bool _isInTopdownBattleView = true;

        /// <summary>
        /// Tracks whether the camera is currently in top‑down battle mode.
        /// Setting the value will fire <see cref="IsInTopdownBattleViewChanged"/>
        /// if the value actually changes.
        /// </summary>
        public bool IsInTopdownBattleView
        {
            get => _isInTopdownBattleView;
            set
            {
                if (_isInTopdownBattleView == value)
                {
                    return;
                }

                _isInTopdownBattleView = value;
                IsInTopdownBattleViewChanged?.Invoke();
                HandleTopdownBattleViewChangedMapGrid();
            }
        }

        public OperationResult HandleTopdownBattleViewChangedMapGrid()
        {
            MapGrid grid = brain.battleBrain.BattleObject.MapGrid;
            if (grid == null)
            {
                return OperationResult.Failure("No MapGrid found in BattleObject");
            }
            else
            {
                try
                {
                    var objectsToHideInTopDown = grid.HideOnTopDownLayerModels;
                    if (objectsToHideInTopDown != null)
                    {
                        foreach (var obj in objectsToHideInTopDown)
                        {
                            obj?.SetActive(!_isInTopdownBattleView);
                        }
                    }
                    var objectsToToggleVisibilityOn = grid.ShowOnTopDownLayerModels;
                    if (objectsToToggleVisibilityOn != null)
                    {
                        foreach (var obj in objectsToToggleVisibilityOn)
                        {
                            obj?.SetActive(_isInTopdownBattleView);
                        }
                    }
                }
                catch (System.Exception)
                {
                    return OperationResult.Successful(); // if one of the lists is empty, it throws an exception, but that's not necessary
                }
            }
            return OperationResult.Successful();
        }

        public UnityEvent IsInTopdownBattleViewChanged = new();
        private System.Action _onInterruptCompleted;
        private System.Action _onPhaseIntroCompleted;
        private bool _hasPlayedFirstPreTurn;
        private float _lastInterruptActivityTime;
        private bool _interruptIsWaitingForPlayerInput;
        private const float INTERRUPT_INACTIVITY_TIMEOUT = 60f;

        public bool IsInterruptQueued => CurrentInterrupt != InterruptType.None;
        public InterruptType CurrentInterrupt { get; private set; } = InterruptType.None;
        public bool InterruptIsWaitingForPlayerInput
        {
            get => _interruptIsWaitingForPlayerInput;
            set
            {
                _interruptIsWaitingForPlayerInput = value;
                if (value)
                {
                    // When we start waiting for input, that's expected activity - reset timer
                    ResetInterruptActivityTimer();
                }
            }
        }

        /// <summary>
        /// Call this whenever the interrupt system is actively doing something (frame updates, player choices, etc.)
        /// to prevent inactivity timeout from triggering.
        /// </summary>
        public void ResetInterruptActivityTimer() =>
            _lastInterruptActivityTime = UnityEngine.Time.time;

        private void Update()
        {
            // Check for stuck interrupts using inactivity timer
            if (CurrentInterrupt != InterruptType.None)
            {
                float inactivityDuration = UnityEngine.Time.time - _lastInterruptActivityTime;

                // Only timeout if we've been inactive AND we're not waiting for player input
                // If we're waiting for player input, that's expected - the player might be taking their time
                if (
                    inactivityDuration > INTERRUPT_INACTIVITY_TIMEOUT
                    && !_interruptIsWaitingForPlayerInput
                )
                {
                    $"BattleSceneFlow: Interrupt {CurrentInterrupt} inactive for {inactivityDuration:F1}s with no player input expected - forcing completion".LogError();
                    CompleteInterrupt();
                }

                // TODO: Add "are you still there?" system for long player input waits
                // If _interruptIsWaitingForPlayerInput is true for more than 5 minutes,
                // show a non-intrusive prompt asking if player is still present.
                // This prevents AFK players from blocking the system indefinitely.
            }
        }

        /// <summary>
        /// Queue an interrupt to be processed at the next appropriate time.
        /// </summary>
        /// <param name="interruptType">The type of interrupt to queue</param>
        /// <param name="onCompleted">Callback to invoke when interrupt finishes</param>
        public ConversationInterruptData QueuedConversationData { get; private set; }

        public void QueueInterrupt(InterruptType interruptType, System.Action onCompleted = null)
        {
            CurrentInterrupt = interruptType;
            _onInterruptCompleted = onCompleted;
            _lastInterruptActivityTime = UnityEngine.Time.time;
            _interruptIsWaitingForPlayerInput = false;

            if (interruptType != InterruptType.Conversation)
            {
                QueuedConversationData = null;
            }
        }

        public void QueueConversation(
            string conversationId = null,
            string startNodeId = null,
            System.Action onCompleted = null
        )
        {
            QueuedConversationData = string.IsNullOrWhiteSpace(conversationId)
                ? null
                : new ConversationInterruptData
                {
                    conversationId = conversationId,
                    startNodeId = startNodeId,
                };
            QueueInterrupt(InterruptType.Conversation, onCompleted);
        }

        /// <summary>
        /// Cleanup method to be called when battle ends.
        /// Clears queued interrupts, resets state, and unsubscribes from events.
        /// </summary>
        public void CleanupBattle()
        {
            CurrentInterrupt = InterruptType.None;
            QueuedConversationData = null;
            _onInterruptCompleted = null;
            _onPhaseIntroCompleted = null;
            _hasPlayedFirstPreTurn = false;
            CurrentMiniBattleState = MiniBattleState.NoBattlePlayerInput;
            _lastInterruptActivityTime = 0f;
            _interruptIsWaitingForPlayerInput = false;
        }

        /// <summary>
        /// Called when the current interrupt has completed.
        /// </summary>
        public void CompleteInterrupt()
        {
            _onInterruptCompleted?.Invoke();
            _onInterruptCompleted = null;
            CurrentInterrupt = InterruptType.None;
            QueuedConversationData = null;
            _interruptIsWaitingForPlayerInput = false;
        }

        public void InitializeMiniBattleState()
        {
            CurrentMiniBattleState = MiniBattleState.NoBattlePlayerInput;
            DisableBattleInput();
            if (_hasPlayedFirstPreTurn)
            {
                OnPreTurn?.Invoke();
            }
            else
            {
                _hasPlayedFirstPreTurn = true;
                OnPreFirstTurn?.Invoke();
            }
        }

        public void BeginComputerControlledPhaseIntro(System.Action onCompleted)
        {
            CurrentMiniBattleState = MiniBattleState.NoBattlePlayerInput;
            _onPhaseIntroCompleted = onCompleted;
            DisableBattleInput();
            OnPreTurn?.Invoke();
        }

        public UnityEvent OnPreFirstTurn = new();
        public UnityEvent OnPreTurn = new();

        public void ProgressMiniBattleState()
        {
            switch (CurrentMiniBattleState)
            {
                case MiniBattleState.NoBattlePlayerInput:
                    HandleNoBattlePlayerInputState();
                    break;

                case MiniBattleState.Conversation:
                    HandleConversationState();
                    break;

                case MiniBattleState.EnableBattlePlayerInput:
                    HandleEnableBattlePlayerInputState();
                    break;

                default:
                    $"BattleSceneFlow: Unknown state {CurrentMiniBattleState}".LogWarning();
                    break;
            }
        }

        private void HandleNoBattlePlayerInputState()
        {
            if (IsInterruptQueued)
            {
                ProcessQueuedInterrupt();
            }
            else if (_onPhaseIntroCompleted != null)
            {
                CurrentMiniBattleState = MiniBattleState.NoBattlePlayerInput;
                var onCompleted = _onPhaseIntroCompleted;
                _onPhaseIntroCompleted = null;
                onCompleted();
            }
            else
            {
                CurrentMiniBattleState = MiniBattleState.EnableBattlePlayerInput;
                EnableBattleInput();
            }
        }

        private void HandleConversationState()
        {
            CurrentMiniBattleState = MiniBattleState.EnableBattlePlayerInput;
            EnableBattleInput();
        }

        private void HandleEnableBattlePlayerInputState()
        {
            CurrentMiniBattleState = MiniBattleState.NoBattlePlayerInput;
            // If TurnRotisserie indicates that this is the start of the player turn, call that event:
            // for now, just call it
            if (brain)
            {
                OnPreTurn?.Invoke();
            }
            DisableBattleInput();
        }

        public void EnableBattleInput() => brain.PublishBattleInputEnabled();

        public void DisableBattleInput() => brain.PublishBattleInputDisabled();

        public virtual void ProcessQueuedInterrupt()
        {
            IsInTopdownBattleView = false;
            switch (CurrentInterrupt)
            {
                case InterruptType.Conversation:
                    CurrentMiniBattleState = MiniBattleState.Conversation;
                    DisableBattleInput();

                    // Start the conversation via the conversation controller
                    var conversationController =
                        FindFirstObjectByType<Conversations.ConversationController>();
                    if (conversationController != null)
                    {
                        if (
                            QueuedConversationData != null
                            && !string.IsNullOrWhiteSpace(QueuedConversationData.conversationId)
                        )
                        {
                            conversationController.StartConversationById(
                                QueuedConversationData.conversationId,
                                QueuedConversationData.startNodeId
                            );
                        }
                        else
                        {
                            "BattleSceneFlow: Conversation interrupt queued without a conversation id.".LogWarning();
                            CompleteInterrupt();
                            break;
                        }

                        // Conversation is actively running, reset activity timer
                        ResetInterruptActivityTimer();
                    }
                    else
                    {
                        "BattleSceneFlow: Conversation queued but no ConversationController found".LogWarning();
                        // No conversation controller, immediately complete
                        CompleteInterrupt();
                    }
                    break;

                // TODO: Handle other interrupt types:
                // case InterruptType.Cutscene:
                //     Play cutscene, call ResetInterruptActivityTimer() every frame while cutscene is playing
                //     Call CompleteInterrupt() when cutscene ends
                // case InterruptType.EventTrigger:
                //     Execute event, call ResetInterruptActivityTimer() during execution
                //     Call CompleteInterrupt() when event finishes

                case InterruptType.None:
                    // No interrupt, just continue
                    break;

                default:
                    // Unknown interrupt type, log warning and clear
                    $"BattleSceneFlow: Unknown interrupt type {CurrentInterrupt}".LogWarning();
                    CompleteInterrupt();
                    break;
            }
        }

        public void HandlePreBattleTransitionToBattleCompleted() =>
            brain?.stateBrain.HandlePreBattleTransitionToBattleCompleted();

        protected override void SubscribeToBrainEvents()
        {
            base.SubscribeToBrainEvents();
            if (brain != null)
            {
                brain.OnPrecomputeCompleted -= HandlePrecomputeCompleted;
                brain.OnPrecomputeCompleted += HandlePrecomputeCompleted;
            }
        }

        protected override void UnsubscribeFromBrainEvents()
        {
            if (brain != null)
            {
                brain.OnPrecomputeCompleted -= HandlePrecomputeCompleted;
            }
            base.UnsubscribeFromBrainEvents();
        }

        protected void HandlePrecomputeCompleted()
        {
            HandlePreBattleTransitionToBattleCompleted();
            HandleTopdownBattleViewChangedMapGrid();
        }

        protected override void OnSegmentReached(int segmentIndex)
        {
            if (segmentIndex < segments.Count)
            {
                CurrentSegment?.onSegmentReached?.Invoke();

                if (
                    CurrentSegment?.stateId != null
                    && CurrentSegment.stateId.EndsWith(BrainStateNames.PreBattle)
                )
                {
                    _hasPlayedFirstPreTurn = false;
                }

                if (
                    CurrentSegment?.stateId != null
                    && CurrentSegment.stateId.Contains(BrainStateNames.PreBattleTransitionToBattle)
                )
                {
                    StartPreLoading?.Invoke();
                    loadingController?.Initialize(progressSceneFlowOnCompletion: false);
                }
            }
        }
    }
}
