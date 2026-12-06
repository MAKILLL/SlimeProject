using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SlimeSwarm
{
    // Сценарий GameObject -> Entity: читает WASD/стрелки в MonoBehaviour и пишет вектор в ECS-синглтон
    public class PlayerInputController : MonoBehaviour
    {
        private EntityManager _em;
        private EntityQuery _inputQuery;
        private bool _ready;

        private void Start()
        {
            Init();
        }

        private void Init()
        {
            // берем главный ECS-мир и его EntityManager из обычного MonoBehaviour
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated) return;

            _em = world.EntityManager;
            _inputQuery = _em.CreateEntityQuery(typeof(PlayerInputData));

            // если синглтона ввода еще нет — создаем его
            if (_inputQuery.CalculateEntityCount() == 0)
            {
                Entity e = _em.CreateEntity(typeof(PlayerInputData));
                _em.SetComponentData(e, new PlayerInputData { MoveDirection = float3.zero });
            }

            _ready = true;
        }

        private void Update()
        {
            if (!_ready)
            {
                Init();
                if (!_ready) return;
            }

            float h = 0f;
            float v = 0f;

            // читаем клавиатуру через новый Unity Input System
            if (Keyboard.current != null)
            {
                var kb = Keyboard.current;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
            }

            // normalizesafe: длина вектора = 1 (по диагонали не быстрее), защита от деления на 0
            float3 dir = math.normalizesafe(new float3(h, 0f, v));

            // передаем чистые данные (float3) в мир Entity
            if (_inputQuery.CalculateEntityCount() > 0)
            {
                Entity inputEntity = _inputQuery.GetSingletonEntity();
                _em.SetComponentData(inputEntity, new PlayerInputData { MoveDirection = dir });
            }
        }
    }
}
