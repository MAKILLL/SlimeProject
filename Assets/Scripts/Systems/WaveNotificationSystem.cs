using Unity.Entities;

namespace SlimeSwarm
{
    // Без [BurstCompile], т.к. вызывает управляемое C#-событие (срабатывает редко — при смене волны)
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial struct WaveNotificationSystem : ISystem
    {
        private int _lastNotifiedWave;

        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<WavesHolder>();
            _lastNotifiedWave = 0;
        }

        public void OnUpdate(ref SystemState state)
        {
            int currentWave = SystemAPI.GetSingleton<WavesHolder>().CurrentWaveIndex;
            if (currentWave > _lastNotifiedWave)
            {
                _lastNotifiedWave = currentWave;
                GameEvents.TriggerWaveCompleted(currentWave);
            }
        }
    }
}
