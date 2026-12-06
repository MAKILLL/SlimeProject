using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace SlimeSwarm
{
    // Двигает башню по вектору из PlayerInputData (синглтон заполняет PlayerInputController)
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(FlowFieldSystem))]
    public partial struct PlayerTowerControlSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<TargetTowerTag>();
            state.RequireForUpdate<PlayerInputData>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            float3 dir = SystemAPI.GetSingleton<PlayerInputData>().MoveDirection;
            if (math.lengthsq(dir) < 0.001f)
                return;

            if (!SystemAPI.TryGetSingletonEntity<TargetTowerTag>(out Entity towerEntity))
                return;

            var transform = SystemAPI.GetComponentRW<LocalTransform>(towerEntity);
            float3 newPos = transform.ValueRO.Position + dir * (12f * SystemAPI.Time.DeltaTime);

            // не даем башне уехать за пределы арены
            newPos.x = math.clamp(newPos.x, -40f, 40f);
            newPos.z = math.clamp(newPos.z, -40f, 40f);
            newPos.y = 1.5f;

            transform.ValueRW.Position = newPos;
        }
    }
}
