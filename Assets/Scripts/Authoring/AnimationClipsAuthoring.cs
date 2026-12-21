using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace SlimeSwarm
{
    // Настройка одного кадра в инспекторе Unity
    [Serializable]
    public struct KeyframeAuthoring
    {
        public float time;
        public Vector3 localOffset;
        public Vector3 localEuler;
        public Vector3 localScale;
    }

    // Настройка одного клипа в инспекторе
    [Serializable]
    public class ClipAuthoring
    {
        public string name;
        public float duration = 0.6f;
        public List<KeyframeAuthoring> keyframes = new List<KeyframeAuthoring>();
    }

    // Запекает список анимационных клипов в неизменяемый BlobAsset (без Animator и Managed-объектов)
    [DisallowMultipleComponent]
    public class AnimationClipsAuthoring : MonoBehaviour
    {
        public float defaultSpeed = 1f;
        public List<ClipAuthoring> clips = new List<ClipAuthoring>();

        public class AnimationClipsBaker : Baker<AnimationClipsAuthoring>
        {
            public override void Bake(AnimationClipsAuthoring authoring)
            {
                if (authoring.clips == null || authoring.clips.Count == 0)
                    return;

                // BlobBuilder собирает плоский бинарный блок в неуправляемой памяти
                using BlobBuilder builder = new BlobBuilder(Allocator.Temp);
                ref AnimationClipSetBlob root = ref builder.ConstructRoot<AnimationClipSetBlob>();

                BlobBuilderArray<AnimationClipBlob> clipsArray = builder.Allocate(ref root.Clips, authoring.clips.Count);

                for (int i = 0; i < authoring.clips.Count; i++)
                {
                    ClipAuthoring srcClip = authoring.clips[i];
                    clipsArray[i].Duration = Mathf.Max(0.01f, srcClip.duration);

                    int keyCount = srcClip.keyframes != null ? srcClip.keyframes.Count : 0;
                    BlobBuilderArray<AnimationKeyframe> keysArray = builder.Allocate(ref clipsArray[i].Keyframes, keyCount);

                    for (int k = 0; k < keyCount; k++)
                    {
                        KeyframeAuthoring srcKey = srcClip.keyframes[k];
                        keysArray[k] = new AnimationKeyframe
                        {
                            Time = srcKey.time,
                            LocalOffset = srcKey.localOffset,
                            LocalRot = quaternion.EulerXYZ(math.radians(srcKey.localEuler)),
                            LocalScale = srcKey.localScale == Vector3.zero ? new float3(1f, 1f, 1f) : (float3)srcKey.localScale
                        };
                    }
                }

                // Persistent — живет всё время жизни сцены; AddBlobAsset регистрирует освобождение памяти в Unity
                BlobAssetReference<AnimationClipSetBlob> blobRef =
                    builder.CreateBlobAssetReference<AnimationClipSetBlob>(Allocator.Persistent);
                AddBlobAsset(ref blobRef, out _);

                Entity entity = GetEntity(TransformUsageFlags.Dynamic);

                AddComponent(entity, new AnimationClipsHolder { ClipsReference = blobRef });
                AddComponent(entity, new AnimationState
                {
                    CurrentClipID = 0,
                    Time = 0f,
                    Speed = authoring.defaultSpeed
                });
                AddComponent(entity, new AnimationTransition
                {
                    Active = 0,
                    NeedsStart = 0
                });

                // PostTransformMatrix применяет локальное смещение/наклон/3D-растяжение поверх LocalTransform
                AddComponent(entity, new PostTransformMatrix { Value = float4x4.identity });
            }
        }
    }
}
