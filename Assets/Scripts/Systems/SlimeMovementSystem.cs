using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace SlimeSwarm
{
    // Система состояния движения: ведет слизней по Flow Field и проверяет преграду лучом
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial struct SlimeMovementSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            // RequireForUpdate: система не вызывает OnUpdate, пока этих компонентов нет в мире
            state.RequireForUpdate<SlimeTag>();
            state.RequireForUpdate<TargetTowerTag>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
            state.RequireForUpdate<FlowFieldData>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (!SystemAPI.TryGetSingletonEntity<TargetTowerTag>(out Entity towerEntity))
                return;

            if (!SystemAPI.TryGetSingletonEntity<FlowFieldData>(out Entity gridEntity))
                return;

            // берем позицию башни, сетку Flow Field и физический CollisionWorld
            float3 towerPosition = SystemAPI.GetComponent<LocalTransform>(towerEntity).Position;
            FlowFieldData gridData = SystemAPI.GetComponent<FlowFieldData>(gridEntity);
            DynamicBuffer<FlowFieldCell> cellsBuffer = SystemAPI.GetBuffer<FlowFieldCell>(gridEntity);
            CollisionWorld collisionWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;

            // битовые маски слоев: луч со слоя слизней (7) ищет только башню (6)
            CollisionFilter rayFilter = new CollisionFilter
            {
                BelongsTo = 1u << 7,
                CollidesWith = 1u << 6,
                GroupIndex = 0
            };

            var job = new SlimeMovementJob
            {
                TargetPosition = towerPosition,
                DeltaTime = SystemAPI.Time.DeltaTime,
                CollisionWorld = collisionWorld,
                RayFilter = rayFilter,
                GridData = gridData,
                FlowFieldCells = cellsBuffer.AsNativeArray(), // AsNativeArray: доступ к буферу как к массиву без копирования
                AttackStateLookup = SystemAPI.GetComponentLookup<SlimeAttackState>(false)
            };

            // ScheduleParallel: раскидывает чанки по всем ядрам CPU и возвращает новый JobHandle
            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }

    // Работает только для живых слизней, у которых включен SlimeMoveState
    [BurstCompile]
    [WithNone(typeof(DeadTag))]
    public partial struct SlimeMovementJob : IJobEntity
    {
        public float3 TargetPosition;
        public float DeltaTime;
        [ReadOnly] public CollisionWorld CollisionWorld; // ReadOnly — безопасно пускать лучи из всех потоков
        public CollisionFilter RayFilter;
        public FlowFieldData GridData;
        [ReadOnly] public NativeArray<FlowFieldCell> FlowFieldCells;
        // разрешаем запись в Lookup, т.к. каждый поток меняет флаг только у своей сущности entity
        [NativeDisableParallelForRestriction] public ComponentLookup<SlimeAttackState> AttackStateLookup;

        public void Execute(
            Entity entity,
            EnabledRefRW<SlimeMoveState> moveState, // фильтр: только сущности с включенным SlimeMoveState
            ref LocalTransform transform,
            in SlimeMovementComponent movement,
            in AnimationState animState,
            ref AnimationTransition animTransition)
        {
            float3 toTarget = TargetPosition - transform.Position;
            toTarget.y = 0f;
            float distanceSq = math.lengthsq(toTarget);

            // подошли на дистанцию атаки — переключаем состояние Move -> Attack и плавно блендим в клип атаки (1)
            if (distanceSq <= movement.AttackRange * movement.AttackRange)
            {
                var attackState = AttackStateLookup.GetEnabledRefRW<SlimeAttackState>(entity);
                StateMachineUtility.SwitchState(moveState, attackState);

                AnimationUtilities.StartAnimationTransition(
                    new TransitionInfo { TargetClipID = 1, TargetTime = 0f, Duration = 0.35f },
                    in animState,
                    ref animTransition);
                return;
            }

            // берем готовый вектор обхода стен из своей клетки Flow Field за O(1)
            int2 cell = FlowFieldSystem.WorldToCell(transform.Position, in GridData);
            float2 flowDir = FlowFieldCells[cell.y * GridData.GridWidth + cell.x].Direction;

            // если мы уже в клетке самой башни (вектор 0), идем прямо на башню
            float3 direction = math.lengthsq(flowDir) > 0.001f
                ? new float3(flowDir.x, 0f, flowDir.y)
                : math.normalizesafe(toTarget);

            // выпускаем луч вперед на 1.5м чуть выше пола (y + 0.4)
            RaycastInput rayInput = new RaycastInput
            {
                Start = transform.Position + new float3(0f, 0.4f, 0f),
                End = transform.Position + new float3(0f, 0.4f, 0f) + direction * 1.5f,
                Filter = RayFilter
            };

            bool hitTower = CollisionWorld.CastRay(rayInput, out RaycastHit hit);

            // LookRotationSafe: поворот в сторону direction (Safe не дает NaN при нулевом векторе)
            transform.Rotation = quaternion.LookRotationSafe(direction, math.up());

            // двигаемся вперед, если не уперлись вплотную в башню (hit.Fraction <= 0.25)
            if (!hitTower || hit.Fraction > 0.25f)
            {
                transform.Position += direction * (movement.MoveSpeed * DeltaTime);
            }
        }
    }
}
