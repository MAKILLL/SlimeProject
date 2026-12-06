using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace SlimeSwarm
{
    // Строит общее поле направлений (Flow Field) к башне на сетке 40x40 (1600 клеток)
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(SlimeMovementSystem))]
    public partial struct FlowFieldSystem : ISystem
    {
        private const int GridWidth = 40;
        private const int GridHeight = 40;
        private const float CellSize = 2.5f;   // 40 * 2.5 = 100м (покрывает всю арену от -50 до +50)
        private const int ObstacleLayer = 8;   // слой стен

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<TargetTowerTag>();
            state.RequireForUpdate<PhysicsWorldSingleton>();

            // храним сетку в DynamicBuffer на синглтоне — Unity сама освободит память при выходе
            Entity gridEntity = state.EntityManager.CreateEntity(typeof(FlowFieldData), typeof(FlowFieldCell));
            state.EntityManager.SetComponentData(gridEntity, new FlowFieldData
            {
                GridWidth = GridWidth,
                GridHeight = GridHeight,
                CellSize = CellSize,
                GridOrigin = new float2(-GridWidth * CellSize * 0.5f, -GridHeight * CellSize * 0.5f),
                LastTargetCell = new int2(-1, -1),
                IsWalkabilityBuilt = false
            });

            // ResizeUninitialized: сразу выделяем 1600 ячеек без лишнего обнуления (заполним сами)
            var buffer = state.EntityManager.GetBuffer<FlowFieldCell>(gridEntity);
            buffer.ResizeUninitialized(GridWidth * GridHeight);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (!SystemAPI.TryGetSingletonEntity<TargetTowerTag>(out Entity towerEntity))
                return;

            if (!SystemAPI.TryGetSingletonEntity<FlowFieldData>(out Entity gridEntity))
                return;

            var gridData = SystemAPI.GetComponentRW<FlowFieldData>(gridEntity);
            var cells = SystemAPI.GetBuffer<FlowFieldCell>(gridEntity);

            // стены статичны, поэтому проверяем проходимость клеток через CheckBox один раз
            if (!gridData.ValueRO.IsWalkabilityBuilt)
            {
                CollisionWorld collisionWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
                BuildWalkabilityGrid(ref collisionWorld, in gridData.ValueRO, ref cells);
                gridData.ValueRW.IsWalkabilityBuilt = true;
            }

            // переводим мировые координаты башни в индекс клетки сетки
            float3 towerPos = SystemAPI.GetComponent<LocalTransform>(towerEntity).Position;
            int2 targetCell = WorldToCell(towerPos, in gridData.ValueRO);

            // оптимизация: пересчитываем поле только если башня перешла в другую клетку
            if (targetCell.x == gridData.ValueRO.LastTargetCell.x &&
                targetCell.y == gridData.ValueRO.LastTargetCell.y)
            {
                return;
            }

            gridData.ValueRW.LastTargetCell = targetCell;
            BuildFlowField(targetCell, in gridData.ValueRO, ref cells);
        }

        // Проверяем проходимость каждой клетки физическим CheckBox по слою стен (8)
        private static void BuildWalkabilityGrid(
            ref CollisionWorld collisionWorld,
            in FlowFieldData data,
            ref DynamicBuffer<FlowFieldCell> cells)
        {
            CollisionFilter obstacleFilter = new CollisionFilter
            {
                BelongsTo = ~0u,
                CollidesWith = 1u << ObstacleLayer,
                GroupIndex = 0
            };

            float half = data.CellSize * 0.45f;
            float3 boxHalfExtents = new float3(half, 1.5f, half);

            for (int z = 0; z < data.GridHeight; z++)
            {
                for (int x = 0; x < data.GridWidth; x++)
                {
                    float3 center = new float3(
                        data.GridOrigin.x + (x + 0.5f) * data.CellSize,
                        1.0f,
                        data.GridOrigin.y + (z + 0.5f) * data.CellSize
                    );

                    // true = в клетке есть стена, ходить нельзя
                    bool blocked = collisionWorld.CheckBox(center, quaternion.identity, boxHalfExtents, obstacleFilter);
                    cells[z * data.GridWidth + x] = new FlowFieldCell
                    {
                        IsWalkable = blocked ? (byte)0 : (byte)1,
                        Direction = float2.zero
                    };
                }
            }
        }

        // 1) волной считаем стоимость пути от цели, 2) для каждой клетки выбираем лучшего соседа
        private static void BuildFlowField(
            int2 targetCell,
            in FlowFieldData data,
            ref DynamicBuffer<FlowFieldCell> cells)
        {
            int total = data.GridWidth * data.GridHeight;
            // Allocator.Temp — самая быстрая временная память на 1 кадр (обязательно Dispose в конце)
            var costs = new NativeArray<int>(total, Allocator.Temp);
            var queue = new NativeQueue<int2>(Allocator.Temp);

            // изначально все клетки недостижимы ("бесконечность")
            for (int i = 0; i < total; i++)
                costs[i] = int.MaxValue;

            // целевая клетка (башня) имеет цену 0 и первой идет в очередь
            costs[targetCell.y * data.GridWidth + targetCell.x] = 0;
            queue.Enqueue(targetCell);

            // 8 направлений: 4 прямых (цена 10) и 4 диагональных (цена 14 ≈ sqrt(2)*10)
            var offsets = new NativeArray<int2>(8, Allocator.Temp);
            offsets[0] = new int2(1, 0);
            offsets[1] = new int2(-1, 0);
            offsets[2] = new int2(0, 1);
            offsets[3] = new int2(0, -1);
            offsets[4] = new int2(1, 1);
            offsets[5] = new int2(1, -1);
            offsets[6] = new int2(-1, 1);
            offsets[7] = new int2(-1, -1);

            // шаг 1: заполняем карту стоимостей (волна от башни во все стороны)
            while (queue.TryDequeue(out int2 cur))
            {
                int curCost = costs[cur.y * data.GridWidth + cur.x];

                for (int i = 0; i < 8; i++)
                {
                    int2 off = offsets[i];
                    int nx = cur.x + off.x;
                    int nz = cur.y + off.y;

                    // проверка границ сетки
                    if (nx < 0 || nx >= data.GridWidth || nz < 0 || nz >= data.GridHeight)
                        continue;

                    int nIdx = nz * data.GridWidth + nx;
                    if (cells[nIdx].IsWalkable == 0)
                        continue;

                    // запрещаем срезать углы стен по диагонали, если боковая клетка заблокирована
                    bool isDiag = off.x != 0 && off.y != 0;
                    if (isDiag && (cells[cur.y * data.GridWidth + nx].IsWalkable == 0 ||
                                   cells[nz * data.GridWidth + cur.x].IsWalkable == 0))
                        continue;

                    int newCost = curCost + (isDiag ? 14 : 10);
                    if (newCost < costs[nIdx])
                    {
                        costs[nIdx] = newCost;
                        queue.Enqueue(new int2(nx, nz));
                    }
                }
            }

            // шаг 2: для каждой клетки ищем соседа с минимальной ценой и сохраняем вектор к нему
            for (int z = 0; z < data.GridHeight; z++)
            {
                for (int x = 0; x < data.GridWidth; x++)
                {
                    int idx = z * data.GridWidth + x;
                    FlowFieldCell cell = cells[idx];

                    if (cell.IsWalkable == 0 || costs[idx] == int.MaxValue)
                    {
                        cell.Direction = float2.zero;
                        cells[idx] = cell;
                        continue;
                    }

                    int bestCost = costs[idx];
                    float2 bestDir = float2.zero;

                    for (int i = 0; i < 8; i++)
                    {
                        int2 off = offsets[i];
                        int nx = x + off.x;
                        int nz = z + off.y;

                        if (nx < 0 || nx >= data.GridWidth || nz < 0 || nz >= data.GridHeight)
                            continue;

                        bool isDiag = off.x != 0 && off.y != 0;
                        if (isDiag && (cells[z * data.GridWidth + nx].IsWalkable == 0 ||
                                       cells[nz * data.GridWidth + x].IsWalkable == 0))
                            continue;

                        int nCost = costs[nz * data.GridWidth + nx];
                        if (nCost < bestCost)
                        {
                            bestCost = nCost;
                            bestDir = math.normalize(new float2(off.x, off.y));
                        }
                    }

                    cell.Direction = bestDir;
                    cells[idx] = cell;
                }
            }

            // освобождаем временные Native-контейнеры
            offsets.Dispose();
            queue.Dispose();
            costs.Dispose();
        }

        // Перевод мировых координат (x, z) в индекс клетки сетки (0..39)
        public static int2 WorldToCell(float3 worldPos, in FlowFieldData data)
        {
            int x = math.clamp((int)math.floor((worldPos.x - data.GridOrigin.x) / data.CellSize), 0, data.GridWidth - 1);
            int z = math.clamp((int)math.floor((worldPos.z - data.GridOrigin.y) / data.CellSize), 0, data.GridHeight - 1);
            return new int2(x, z);
        }
    }
}
