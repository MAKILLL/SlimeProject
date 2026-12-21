using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Physics;
using Unity.Physics.Systems;

namespace SlimeSwarm
{
    // Запускается в группе физики сразу после шага симуляции столкновений
    [UpdateInGroup(typeof(PhysicsSystemGroup))]
    [UpdateAfter(typeof(PhysicsSimulationGroup))]
    public partial struct PhysicsEventsSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            // не обновляемся, пока нет физического мира, башни и слизней
            state.RequireForUpdate<SimulationSingleton>();
            state.RequireForUpdate<TargetTowerTag>();
            state.RequireForUpdate<SlimeTag>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // берем синглтон симуляции, в котором лежат все коллизии текущего шага
            var simulation = SystemAPI.GetSingleton<SimulationSingleton>();

            var job = new SlimeCollisionEventJob
            {
                TowerLookup = SystemAPI.GetComponentLookup<TargetTowerTag>(true),          // true = только чтение
                SlimeLookup = SystemAPI.GetComponentLookup<SlimeTag>(true),
                DamageBufferLookup = SystemAPI.GetBufferLookup<DamageBufferElement>(false), // false = чтение и запись
                HealthLookup = SystemAPI.GetComponentLookup<HealthComponent>(false)
            };

            // планируем джоб через simulation, прокидывая зависимости
            state.Dependency = job.Schedule(simulation, state.Dependency);
        }
    }

    // ICollisionEventsJob всегда однопоточный, поэтому можно писать в Lookup напрямую без ECB
    [BurstCompile]
    public partial struct SlimeCollisionEventJob : ICollisionEventsJob
    {
        [ReadOnly] public ComponentLookup<TargetTowerTag> TowerLookup;
        [ReadOnly] public ComponentLookup<SlimeTag> SlimeLookup;
        public BufferLookup<DamageBufferElement> DamageBufferLookup;
        public ComponentLookup<HealthComponent> HealthLookup;

        public void Execute(CollisionEvent collisionEvent)
        {
            Entity a = collisionEvent.EntityA;
            Entity b = collisionEvent.EntityB;

            // проверяем обе стороны, т.к. порядок EntityA и EntityB не гарантирован
            if (TowerLookup.HasComponent(a) && SlimeLookup.HasComponent(b))
                ApplyDamage(a, b);
            else if (TowerLookup.HasComponent(b) && SlimeLookup.HasComponent(a))
                ApplyDamage(b, a);
        }

        private void ApplyDamage(Entity towerEntity, Entity slimeEntity)
        {
            // кладем удар в DynamicBuffer башни — его спишет TowerDamageBufferSystem
            if (DamageBufferLookup.TryGetBuffer(towerEntity, out DynamicBuffer<DamageBufferElement> damageBuffer))
                damageBuffer.Add(new DamageBufferElement { Value = 5f });

            // обнуляем HP слизня — его удалит SlimeHealthSystem в конце кадра
            if (HealthLookup.TryGetRefRW(slimeEntity, out RefRW<HealthComponent> slimeHealth))
                slimeHealth.ValueRW.Current = 0f;
        }
    }
}
