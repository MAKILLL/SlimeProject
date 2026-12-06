using Unity.Burst;
using Unity.Entities;

namespace SlimeSwarm
{
    // Выключает текущее состояние и включает новое (без смены архетипа/чанка)
    [BurstCompile]
    public static class StateMachineUtility
    {
        [BurstCompile]
        public static void SwitchState<TFrom, TTo>(EnabledRefRW<TFrom> fromTag, EnabledRefRW<TTo> toTag)
            where TFrom : unmanaged, IComponentData, IEnableableComponent, IStateTag
            where TTo : unmanaged, IComponentData, IEnableableComponent, IStateTag
        {
            fromTag.ValueRW = false;
            toTag.ValueRW = true;
        }
    }
}
