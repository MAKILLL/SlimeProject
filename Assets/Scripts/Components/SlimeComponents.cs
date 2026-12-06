using Unity.Entities;
using Unity.Mathematics;

namespace SlimeSwarm
{
    public struct SlimeTag : IComponentData { }
    public struct TargetTowerTag : IComponentData { }

    public struct HealthComponent : IComponentData
    {
        public float Current;
        public float Max;
    }

    public struct SlimeMovementComponent : IComponentData
    {
        public float MoveSpeed;
        public float AttackRange;
    }

    public struct TowerComponent : IComponentData
    {
        public float Health;
        public float MaxHealth;
        public float AttackRadius;
        public float DamagePerSecond;
    }

    // выключаемый тег смерти (не переносит сущность в другой чанк)
    public struct DeadTag : IComponentData, IEnableableComponent { }

    // синглтон со ссылками на Entity-префабы слизней
    public struct PrefabHolder : IComponentData
    {
        public Entity GreenSlimePrefab;
        public Entity RedSlimePrefab;
    }

    public enum EnemyType : byte
    {
        Green = 0,
        Red = 1
    }

    // структуры для неизменяемого BlobAsset расписания волн
    public struct EnemyInWave
    {
        public EnemyType EnemyType;
        public int Amount;
    }

    public struct Wave
    {
        public float WaitTimeBeforeWave;
        public BlobArray<EnemyInWave> Enemies;
    }

    public struct WavesBlob
    {
        public BlobArray<Wave> Waves;
    }

    public struct WavesHolder : IComponentData
    {
        public BlobAssetReference<WavesBlob> WavesReference;
        public int CurrentWaveIndex;
        public float WaveTimer;
        public bool AllWavesSpawned;
    }

    // динамический буфер входящего урона башни (8 элементов прямо в чанке)
    [InternalBufferCapacity(8)]
    public struct DamageBufferElement : IBufferElementData
    {
        public float Value;
    }

    public struct RandomHolder : IComponentData
    {
        public Unity.Mathematics.Random Random;
    }

    // синглтон ввода: пишется из MonoBehaviour, читается в Burst-системе
    public struct PlayerInputData : IComponentData
    {
        public float3 MoveDirection;
    }

    // синглтон для UI: заполняется в Burst-системе FindNearestSlimeSystem
    public struct NearestSlimeInfo : IComponentData
    {
        public float Distance;
        public float Health;
        public bool HasTarget;
    }

    // теги состояний машины состояний (включен всегда только один)
    public interface IStateTag { }
    public struct SlimeMoveState : IComponentData, IEnableableComponent, IStateTag { }
    public struct SlimeAttackState : IComponentData, IEnableableComponent, IStateTag { }

    // параметры и ячейки навигационной сетки Flow Field
    public struct FlowFieldData : IComponentData
    {
        public int GridWidth;
        public int GridHeight;
        public float CellSize;
        public float2 GridOrigin;
        public int2 LastTargetCell;
        public bool IsWalkabilityBuilt;
    }

    [InternalBufferCapacity(0)]
    public struct FlowFieldCell : IBufferElementData
    {
        public byte IsWalkable;  // 1 — проходима, 0 — стена
        public float2 Direction; // направление движения к цели
    }
}
