using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace SlimeSwarm
{
    // Система состояния атаки: работает после движения и только для атакующих слизней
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

            var job = new SlimeAttackJob
            {
                TargetPosition = SystemAPI.GetComponent<LocalTransform>(towerEntity).Position,
                ElapsedTime = (float)SystemAPI.Time.ElapsedTime,
                MoveStateLookup = SystemAPI.GetComponentLookup<SlimeMoveState>(false)
            };

            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }

    [BurstCompile]
    [WithNone(typeof(DeadTag))]
    public partial struct SlimeAttackJob : IJobEntity
    {
        public float3 TargetPosition;
        public float ElapsedTime;
        // безопасно в параллельном джобе, т.к. каждый поток меняет только свою entity
        [NativeDisableParallelForRestriction] public ComponentLookup<SlimeMoveState> MoveStateLookup;

        public void Execute(
            Entity entity,
            EnabledRefRW<SlimeAttackState> attackState, // берем только сущности с включенным SlimeAttackState
            ref LocalTransform transform,
            in SlimeMovementComponent movement)
        {
            float3 toTarget = TargetPosition - transform.Position;
            toTarget.y = 0f;
            float distanceSq = math.lengthsq(toTarget);

            // +0.8м гистерезис, чтобы на границе радиуса слизень не дергался между состояниями
            float disengageRange = movement.AttackRange + 0.8f;
            if (distanceSq > disengageRange * disengageRange)
            {
                // башня уехала (WASD) — сбрасываем масштаб и возвращаем в состояние движения
                transform.Scale = 1f;
                var moveState = MoveStateLookup.GetEnabledRefRW<SlimeMoveState>(entity);
                StateMachineUtility.SwitchState(attackState, moveState);
                return;
            }

            // поворачиваемся лицом к башне
            if (distanceSq > 0.001f)
            {
                transform.Rotation = quaternion.LookRotationSafe(math.normalize(toTarget), math.up());
            }

            // легкая пульсация, чтобы визуально отличать состояние атаки
            transform.Scale = 1.0f + 0.15f * math.sin(ElapsedTime * 10f);
        }
    }
}
