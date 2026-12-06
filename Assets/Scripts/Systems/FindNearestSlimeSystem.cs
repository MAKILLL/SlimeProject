using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace SlimeSwarm
{
    // Ищет ближайшего к башне слизня в Burst и кладет итог в синглтон NearestSlimeInfo для HUD
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(SlimeMovementSystem))]
    public partial struct FindNearestSlimeSystem : ISystem
    {
        private float _timer;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<TargetTowerTag>();
            _timer = 0f;

            // создаем сущность-синглтон, откуда HUD будет читать готовый результат
            Entity e = state.EntityManager.CreateEntity(typeof(NearestSlimeInfo));
            state.EntityManager.SetComponentData(e, new NearestSlimeInfo { HasTarget = false });
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // не гоняем поиск каждый кадр — обновляем раз в 0.15 сек (как HUD)
            _timer += SystemAPI.Time.DeltaTime;
            if (_timer < 0.15f)
                return;
            _timer = 0f;

            if (!SystemAPI.TryGetSingletonEntity<TargetTowerTag>(out Entity towerEntity))
                return;

            float3 towerPos = SystemAPI.GetComponent<LocalTransform>(towerEntity).Position;
            float minDistSq = float.MaxValue;
            float nearestHp = 0f;
            bool found = false;

            // сравниваем квадраты расстояний (distancesq), чтобы не считать дорогой sqrt в цикле
            foreach (var (health, transform) in SystemAPI.Query<RefRO<HealthComponent>, RefRO<LocalTransform>>()
                         .WithAll<SlimeTag>()
                         .WithNone<DeadTag>())
            {
                float distSq = math.distancesq(transform.ValueRO.Position, towerPos);
                if (distSq < minDistSq)
                {
                    minDistSq = distSq;
                    nearestHp = health.ValueRO.Current;
                    found = true;
                }
            }

            // записываем всего 12 байт результата; sqrt вызываем один раз для победителя
            if (SystemAPI.TryGetSingletonRW<NearestSlimeInfo>(out RefRW<NearestSlimeInfo> info))
            {
                info.ValueRW.HasTarget = found;
                info.ValueRW.Distance = found ? math.sqrt(minDistSq) : 0f;
                info.ValueRW.Health = nearestHp;
            }
        }
    }
}
