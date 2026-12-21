using Unity.Burst;

namespace SlimeSwarm
{
    // Утилита для запуска плавного перехода между клипами из любой Burst-системы или джоба
    [BurstCompile]
    public static class AnimationUtilities
    {
        [BurstCompile]
        public static void StartAnimationTransition(
            in TransitionInfo info,
            in AnimationState currentState,
            ref AnimationTransition transition)
        {
            // не запускаем переход, если этот клип уже проигрывается
            if (transition.Active == 0 && info.TargetClipID == currentState.CurrentClipID)
                return;

            // не перезапускаем переход, если мы уже переходим в этот же клип
            if (transition.Active == 1 && info.TargetClipID == transition.TargetClipID)
                return;

            transition.Active = 1;
            transition.NeedsStart = 1;
            transition.Elapsed = 0f;

            transition.Duration = info.Duration;
            transition.TargetClipID = info.TargetClipID;
            transition.TargetTime = info.TargetTime;
        }
    }
}
