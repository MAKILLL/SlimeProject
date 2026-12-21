using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace SlimeSwarm
{
    // Система состояния атаки: бьет башню через DamageBuffer и возвращает в движение, если башня уехала
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(SlimeMovementSystem))]
    public partial struct SlimeAttackSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SlimeTag>();
            state.RequireForUpdate<TargetTowerTag>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (!SystemAPI.TryGetSingletonEntity<TargetTowerTag>(out Entity towerEntity))
                return;

            var ecbSingleton = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>();
            var ecb = ecbSingleton.CreateCommandBuffer(state.WorldUnmanaged);

            var job = new SlimeAttackJob
            {
                TowerEntity = towerEntity,
                TargetPosition = SystemAPI.GetComponent<LocalTransform>(towerEntity).Position,
                DamagePerFrame = 2f * SystemAPI.Time.DeltaTime,
                MoveStateLookup = SystemAPI.GetComponentLookup<SlimeMoveState>(false),
                Ecb = ecb.AsParallelWriter()
            };

            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }

    [BurstCompile]
    [WithNone(typeof(DeadTag))]
    public partial struct SlimeAttackJob : IJobEntity
    {
        public Entity TowerEntity;
        public float3 TargetPosition;
        public float DamagePerFrame;
        // безопасно в параллельном джобе, т.к. каждый поток меняет только свою entity
        [NativeDisableParallelForRestriction] public ComponentLookup<SlimeMoveState> MoveStateLookup;
        public EntityCommandBuffer.ParallelWriter Ecb;

        public void Execute(
            [ChunkIndexInQuery] int chunkIndexInQuery,
            Entity entity,
            EnabledRefRW<SlimeAttackState> attackState, // берем только сущности с включенным SlimeAttackState
            ref LocalTransform transform,
            in SlimeMovementComponent movement,
            in AnimationState animState,
            ref AnimationTransition animTransition)
        {
            float3 toTarget = TargetPosition - transform.Position;
            toTarget.y = 0f;
            float distanceSq = math.lengthsq(toTarget);

            // +0.8м гистерезис, чтобы на границе радиуса слизень не дергался между состояниями
            float disengageRange = movement.AttackRange + 0.8f;
            if (distanceSq > disengageRange * disengageRange)
            {
                // башня уехала (WASD) — возвращаем в движение и плавно блендим обратно в клип ходьбы (0)
                var moveState = MoveStateLookup.GetEnabledRefRW<SlimeMoveState>(entity);
                StateMachineUtility.SwitchState(attackState, moveState);

                AnimationUtilities.StartAnimationTransition(
                    new TransitionInfo { TargetClipID = 0, TargetTime = 0f, Duration = 0.35f },
                    in animState,
                    ref animTransition);
                return;
            }

            // поворачиваемся лицом к башне (саму анимацию выпада делает AnimationPlayerSystem)
            if (distanceSq > 0.001f)
            {
                transform.Rotation = quaternion.LookRotationSafe(math.normalize(toTarget), math.up());
            }

            // добавляем урон в DynamicBuffer башни через ParallelWriter (спишет TowerDamageBufferSystem)
            Ecb.AppendToBuffer(chunkIndexInQuery, TowerEntity, new DamageBufferElement { Value = DamagePerFrame });
        }
    }
}
