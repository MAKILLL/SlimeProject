using Unity.Entities;
using Unity.Mathematics;

namespace SlimeSwarm
{
    // Один ключевой кадр анимации (чистые unmanaged-данные для BlobAsset)
    public struct AnimationKeyframe
    {
        public float Time;           // момент времени в секундах
        public float3 LocalOffset;   // локальное смещение (прыжок вверх, выпад вперед)
        public quaternion LocalRot;  // локальный наклон/поворот
        public float3 LocalScale;    // 3D-масштаб (растягивание и сжатие)
    }

    // Один анимационный клип внутри BlobAsset
    public struct AnimationClipBlob
    {
        public float Duration;
        public BlobArray<AnimationKeyframe> Keyframes;
    }

    // Набор всех клипов сущности в неизменяемом бинарном BlobAsset
    public struct AnimationClipSetBlob
    {
        public BlobArray<AnimationClipBlob> Clips;
    }

    // Ссылка на Blob с клипами (общая для всех слизней одного префаба, без копирования памяти)
    public struct AnimationClipsHolder : IComponentData
    {
        public BlobAssetReference<AnimationClipSetBlob> ClipsReference;
    }

    // Текущее состояние проигрывания анимации у конкретного слизня
    public struct AnimationState : IComponentData
    {
        public int CurrentClipID; // индекс активного клипа (0 = ходьба, 1 = атака)
        public float Time;        // текущее время внутри клипа
        public float Speed;       // множитель скорости проигрывания
    }

    // Данные плавного перехода (блендинга) между двумя клипами
    public struct AnimationTransition : IComponentData
    {
        public int TargetClipID;  // в какой клип переходим
        public float TargetTime;  // текущее время целевого клипа во время перехода
        public float Duration;    // длительность плавного перехода (сек)
        public float Elapsed;     // сколько секунд перехода уже прошло
        public byte Active;       // 1 — переход идет, 0 — обычное проигрывание
        public byte NeedsStart;   // 1 — инициализировать старт перехода на первом кадре
    }

    // Временная структура-параметр для запуска перехода через AnimationUtilities
    public struct TransitionInfo
    {
        public int TargetClipID;
        public float TargetTime;
        public float Duration;
    }
}
