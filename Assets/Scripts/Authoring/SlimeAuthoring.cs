using Unity.Entities;
using UnityEngine;

namespace SlimeSwarm
{
    [DisallowMultipleComponent]
    public class SlimeAuthoring : MonoBehaviour
    {
        public float maxHealth = 100f;
        public float moveSpeed = 5.0f;
        public float attackRange = 3.5f;

        public class SlimeBaker : Baker<SlimeAuthoring>
        {
            public override void Bake(SlimeAuthoring authoring)
            {
                Entity entity = GetEntity(TransformUsageFlags.Dynamic);

                AddComponent(entity, new SlimeTag());
                AddComponent(entity, new HealthComponent
                {
                    Current = authoring.maxHealth,
                    Max = authoring.maxHealth
                });
                AddComponent(entity, new SlimeMovementComponent
                {
                    MoveSpeed = authoring.moveSpeed,
                    AttackRange = authoring.attackRange
                });

                AddComponent(entity, new DeadTag());
                SetComponentEnabled<DeadTag>(entity, false);

                // стартовое состояние машины состояний — движение
                AddComponent(entity, new SlimeMoveState());
                AddComponent(entity, new SlimeAttackState());
                SetComponentEnabled<SlimeMoveState>(entity, true);
                SetComponentEnabled<SlimeAttackState>(entity, false);
            }
        }
    }
}
