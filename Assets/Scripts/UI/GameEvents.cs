using System;

namespace SlimeSwarm
{
    // C#-событие для передачи редких уведомлений из ECS в UI
    public static class GameEvents
    {
        public static event Action<int> OnWaveCompleted;

        public static void TriggerWaveCompleted(int waveIndex)
        {
            OnWaveCompleted?.Invoke(waveIndex);
        }
    }
}
