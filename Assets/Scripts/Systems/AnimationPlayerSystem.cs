using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace SlimeSwarm
{
    // Система проигрывания и плавного смешивания анимационных клипов (100% Burst + Jobs)
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(SlimeAttackSystem))]
    public partial struct AnimationPlayerSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<AnimationClipsHolder>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var job = new AnimationPlayerJob
            {
                DeltaTime = SystemAPI.Time.DeltaTime
            };

            // обрабатываем анимации всех сущностей параллельно на всех ядрах CPU
            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }

    // Параллельный джоб выборки ключевых кадров из BlobAsset и плавного блендинга
    [BurstCompile]
    [WithNone(typeof(DeadTag))]
    public partial struct AnimationPlayerJob : IJobEntity
    {
        public float DeltaTime;

        public void Execute(
            in AnimationClipsHolder clipsHolder,
            ref AnimationState animState,
            ref AnimationTransition transition,
            ref PostTransformMatrix postTransform)
        {
            if (!clipsHolder.ClipsReference.IsCreated)
                return;

            ref AnimationClipSetBlob clipSet = ref clipsHolder.ClipsReference.Value;
            int clipCount = clipSet.Clips.Length;
            if (clipCount == 0)
                return;

            int curIdx = math.clamp(animState.CurrentClipID, 0, clipCount - 1);
            animState.Time += DeltaTime * animState.Speed;

            // 1. Обычное проигрывание одного клипа (когда переход не активен)
            if (transition.Active == 0)
            {
                SampleClip(ref clipSet.Clips[curIdx], animState.Time, out float3 pos, out quaternion rot, out float3 scale);
                // TRS собирает матрицу смещения, поворота и 3D-масштаба без влияния на позицию LocalTransform
                postTransform.Value = float4x4.TRS(pos, rot, scale);
                return;
            }

            // 2. Первый кадр старта перехода: сбрасываем флаг NeedsStart
            if (transition.NeedsStart == 1)
            {
                transition.NeedsStart = 0;
                transition.Elapsed = 0f;
            }

            // 3. Плавный переход: семплируем старый и новый клип одновременно и смешиваем их
            int targetIdx = math.clamp(transition.TargetClipID, 0, clipCount - 1);
            transition.TargetTime += DeltaTime * animState.Speed;
            transition.Elapsed += DeltaTime;

            SampleClip(ref clipSet.Clips[curIdx], animState.Time, out float3 posA, out quaternion rotA, out float3 scaleA);
            SampleClip(ref clipSet.Clips[targetIdx], transition.TargetTime, out float3 posB, out quaternion rotB, out float3 scaleB);

            // smoothstep делает плавное ускорение и замедление смешивания (0 -> 1)
            float rawT = math.saturate(transition.Elapsed / math.max(0.001f, transition.Duration));
            float blend = math.smoothstep(0f, 1f, rawT);

            float3 finalPos = math.lerp(posA, posB, blend);
            quaternion finalRot = math.slerp(rotA, rotB, blend); // slerp — сферическая интерполяция поворотов
            float3 finalScale = math.lerp(scaleA, scaleB, blend);

            postTransform.Value = float4x4.TRS(finalPos, finalRot, finalScale);

            // 4. Завершение перехода: целевой клип становится текущим
            if (transition.Elapsed >= transition.Duration)
            {
                animState.CurrentClipID = targetIdx;
                animState.Time = transition.TargetTime;
                transition.Active = 0;
                transition.NeedsStart = 0;
            }
        }

        // Выборка позы клипа в заданный момент времени с интерполяцией между соседними кадрами
        private static void SampleClip(
            ref AnimationClipBlob clip,
            float time,
            out float3 pos,
            out quaternion rot,
            out float3 scale)
        {
            int count = clip.Keyframes.Length;
            if (count == 0)
            {
                pos = float3.zero;
                rot = quaternion.identity;
                scale = new float3(1f, 1f, 1f);
                return;
            }

            if (count == 1)
            {
                pos = clip.Keyframes[0].LocalOffset;
                rot = clip.Keyframes[0].LocalRot;
                scale = clip.Keyframes[0].LocalScale;
                return;
            }

            // зацикливаем время внутри длительности клипа (fmod — остаток от деления для float)
            float duration = math.max(0.001f, clip.Duration);
            float tClip = math.fmod(time, duration);
            if (tClip < 0f) tClip += duration;

            // ищем пару соседних ключевых кадров вокруг tClip
            int k0 = count - 1;
            int k1 = 0;
            for (int i = 0; i < count - 1; i++)
            {
                if (tClip >= clip.Keyframes[i].Time && tClip <= clip.Keyframes[i + 1].Time)
                {
                    k0 = i;
                    k1 = i + 1;
                    break;
                }
            }

            AnimationKeyframe frameA = clip.Keyframes[k0];
            AnimationKeyframe frameB = clip.Keyframes[k1];

            float span = (k1 > k0)
                ? (frameB.Time - frameA.Time)
                : (duration - frameA.Time + frameB.Time);
            float localTime = (k1 > k0)
                ? (tClip - frameA.Time)
                : (tClip >= frameA.Time ? tClip - frameA.Time : duration - frameA.Time + tClip);

            float alpha = span > 0.0001f ? math.saturate(localTime / span) : 0f;

            pos = math.lerp(frameA.LocalOffset, frameB.LocalOffset, alpha);
            rot = math.slerp(frameA.LocalRot, frameB.LocalRot, alpha);
            scale = math.lerp(frameA.LocalScale, frameB.LocalScale, alpha);
        }
    }
}
