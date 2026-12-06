using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace SlimeSwarm
{
    // Система проверки здоровья и удаления погибших слизней
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(TowerDefenseSystem))]
    public partial struct SlimeHealthSystem : ISystem
    {
        private EntityQuery _aliveSlimesQuery;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SlimeTag>();

            // WithDisabled<DeadTag>: берем только живых, у которых тег смерти выключен
            _aliveSlimesQuery = SystemAPI.QueryBuilder()
                .WithAll<HealthComponent, SlimeTag>()
                .WithDisabled<DeadTag>()
                .Build();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // EndSimulationECB сам применит все команды удаления в конце кадра без Complete()
            var ecbSingleton = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>();
            var ecb = ecbSingleton.CreateCommandBuffer(state.WorldUnmanaged);

            var job = new SlimeDeathJob
            {
                Ecb = ecb.AsParallelWriter() // AsParallelWriter нужен для записи команд из разных потоков
            };

            // Запускаем джоб проверки смертей асинхронно
            state.Dependency = job.ScheduleParallel(_aliveSlimesQuery, state.Dependency);
        }
    }

    // Параллельный джоб выявления погибших сущностей
    [BurstCompile]
    public partial struct SlimeDeathJob : IJobEntity
    {
        public EntityCommandBuffer.ParallelWriter Ecb;

        // ChunkIndexInQuery: индекс чанка нужен, чтобы команды из разных потоков применились в одном порядке
        public void Execute(
            [ChunkIndexInQuery] int chunkIndexInQuery,
            Entity entity,
            in HealthComponent health)
        {
            if (health.Current <= 0f)
            {
                // SetComponentEnabled включает тег без смены архетипа, DestroyEntity удалит сущность
                Ecb.SetComponentEnabled<DeadTag>(chunkIndexInQuery, entity, true);
                Ecb.DestroyEntity(chunkIndexInQuery, entity);
            }
        }
    }
}
