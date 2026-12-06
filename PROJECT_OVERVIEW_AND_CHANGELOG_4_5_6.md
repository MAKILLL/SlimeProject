# Полный разбор проекта: папки, скрипты, изменения в 4–6 практиках и доп. инфа

Этот файл — **карта всего проекта целиком**. Он нужен, чтобы свободно ориентироваться в папках, уверенно отвечать на вопросы «а что ты вообще добавил в 4/5/6 работе?», «в каком порядке работают системы?» и «почему сделано именно так, а не иначе?».

---

## 1. Что конкретно мы добавили/сделали в 4, 5 и 6 практиках

### Практика №4 — Физика (`Unity Physics`)
* **Установили пакет:** `com.unity.physics` (версия `1.4.7`, подключён локально в `Packages/manifest.json` как `"file:com.unity.physics"`).
* **Настроили сцену (`SlimeSceneAutoSetup.cs`):**
  * Добавили на сабсцену `PhysicsStep` (`SimulationType = UnityPhysics`, гравитация `(0, -9.81, 0)`, `SolverIterationCount = 1`, `MultiThreaded = true`).
  * Добавили слои **`Tower` (6)** и **`Slime` (7)**, настроили `includeLayers / excludeLayers`, чтобы слизни сталкивались только с башней (и не тормозили, сталкиваясь друг с другом и с полом).
  * Включили **`providesContacts = true` только на башне** (на слизнях `false`).
  * Удалили `MeshCollider` с пола `ArenaPlane`.
* **Написали/изменили код:**
  * В [`SlimeMovementSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/SlimeMovementSystem.cs) добавили `[ReadOnly] CollisionWorld` и вызов **`CollisionWorld.CastRay`** с фильтром на слой башни внутри параллельного `SlimeMovementJob : IJobEntity`.
  * Создали [`PhysicsEventsSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/PhysicsEventsSystem.cs) с джобом **`SlimeCollisionEventJob : ICollisionEventsJob`** (проверка пары `EntityA / EntityB` в обе стороны, списание 5 HP башне и обнуление HP слизня).

### Практика №5 — Взаимодействие `Entity` и `GameObject`
* **Добавили компоненты (`SlimeComponents.cs`):**
  * `PlayerInputData` — синглтон вектора движения с клавиатуры.
  * `NearestSlimeInfo` — синглтон готовых данных о ближайшем враге (`Distance`, `Health`, `HasTarget`).
* **Добавили новые скрипты (3 сценария обмена):**
  1. [`PlayerInputController.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/UI/PlayerInputController.cs) (`MonoBehaviour`) + [`PlayerTowerControlSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/PlayerTowerControlSystem.cs) (`ISystem` с Burst) — ввод WASD → движение башни.
  2. [`FindNearestSlimeSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/FindNearestSlimeSystem.cs) (`ISystem` с Burst) — поиск ближайшего слизня в Burst раз в 0.15 сек → вывод в HUD.
  3. [`WaveNotificationSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/WaveNotificationSystem.cs) (`ISystem` без Burst) + [`GameEvents.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/UI/GameEvents.cs) — редкое C#-событие `OnWaveCompleted` при смене волны.
* **Обновили [`SlimeSwarmHUD.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/UI/SlimeSwarmHUD.cs):**
  * Подписали на `GameEvents.OnWaveCompleted`, вывели ближайшего слизня, перевели с `OnGUI` на чёткий uGUI `Canvas` (`ConstantPixelSize` + `pixelPerfect = true`).
  * В `SlimeSceneAutoSetup.cs` повесили `PlayerInputController` на `Main Camera`.

### Практика №6 — Поиск пути (`Flow Field`) и `State Machine`
* **Добавили компоненты (`SlimeComponents.cs`):**
  * `FlowFieldData` и `FlowFieldCell : IBufferElementData` — сетка `40×40` (1 600 клеток).
  * `IStateTag`, `SlimeMoveState`, `SlimeAttackState` (`IEnableableComponent`) — теги состояний.
* **Добавили новые скрипты:**
  * [`FlowFieldSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/FlowFieldSystem.cs) — сканирование стен через `CollisionWorld.CheckBox`, волновой расчёт стоимостей (`10` прямо, `14` диагональ, без срезания углов), расчёт векторов `Direction` (пересчитывается только при смене клетки башни).
  * [`StateMachineUtility.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/StateMachineUtility.cs) — шаблонное переключение `SwitchState<TFrom, TTo>`.
  * [`SlimeAttackSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/SlimeAttackSystem.cs) — состояние атаки (пульсация у башни + возврат в `SlimeMoveState`, если башня уехала).
* **Обновили существующие скрипты и сцену:**
  * [`SlimeAuthoring.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Authoring/SlimeAuthoring.cs) — добавляет оба тега состояния при запекании (`SlimeMoveState = true`, `SlimeAttackState = false`).
  * [`SlimeMovementSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/SlimeMovementSystem.cs) — теперь работает только для `SlimeMoveState`, берёт направление из `FlowFieldCells` и переключает состояние на `SlimeAttackState` у башни.
  * [`SlimeSceneAutoSetup.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Editor/SlimeSceneAutoSetup.cs) — добавил слой **`Obstacle` (8)**, 4 стены вокруг центра арены, перевёл слизней на кубы (12 треугольников) и отключил тени для высокого FPS на слабых ПК.
  * [`SlimeSwarmHUD.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/UI/SlimeSwarmHUD.cs) — добавил счётчик состояний `Состояния: Движ. X | Атака Y`.

---

## 2. Полный разбор всех папок и скриптов проекта

### Папка `Assets/Editor/` (Редакторные скрипты — в билд не попадают)
* **[`SlimeSceneAutoSetup.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Editor/SlimeSceneAutoSetup.cs)**  
  Пункт меню `Tools -> Slime Swarm -> Setup Scene`. Автоматически создаёт слои (`Tower`, `Slime`, `Obstacle`), материалы, префабы зелёного и красного слизня, под-сцену `SlimeSubScene.unity` (физика, пол, башня, 4 стены, синглтон префабов, волны) и главную сцену `SlimeSwarmArena.unity` (камера, свет, HUD, ввод, SubScene).

### Папка `Assets/Scripts/Components/` (Чистые данные — только `struct`, без логики)
* **[`SlimeComponents.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Components/SlimeComponents.cs)**  
  Все компоненты проекта в одном файле:
  * Теги: `SlimeTag`, `TargetTowerTag`, `DeadTag` (`IEnableableComponent`).
  * Характеристики: `HealthComponent`, `SlimeMovementComponent`, `TowerComponent`.
  * П2 (память): `PrefabHolder`, `WavesBlob / Wave / EnemyInWave`, `WavesHolder`, `DamageBufferElement` (`IBufferElementData`), `RandomHolder`.
  * П5 (гибрид): `PlayerInputData`, `NearestSlimeInfo`.
  * П6 (навигация и FSM): `IStateTag`, `SlimeMoveState`, `SlimeAttackState`, `FlowFieldData`, `FlowFieldCell`.

### Папка `Assets/Scripts/Authoring/` (Бейкеры — переводят GameObject сабсцены в Entity)
* **[`SlimeAuthoring.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Authoring/SlimeAuthoring.cs)** — запекает префаб слизня: добавляет `SlimeTag`, `HealthComponent`, `SlimeMovementComponent`, выключенный `DeadTag`, включённый `SlimeMoveState` и выключенный `SlimeAttackState`.
* **[`TargetTowerAuthoring.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Authoring/TargetTowerAuthoring.cs)** — запекает башню: добавляет `TargetTowerTag`, `TowerComponent` и пустой буфер `DamageBufferElement`.
* **[`PrefabHolderAuthoring.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Authoring/PrefabHolderAuthoring.cs)** — конвертирует GameObject-префабы слизней в `Entity` и кладёт в синглтон `PrefabHolder` (П2).
* **[`WavesAuthoring.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Authoring/WavesAuthoring.cs)** — упаковывает список волн из инспектора в неизменяемый `BlobAssetReference<WavesBlob>` через `BlobBuilder` и создаёт синглтон `RandomHolder` (П2).

### Папка `Assets/Scripts/Systems/` (Вся игровая логика ECS)
* **[`WaveSystemGroup.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/WaveSystemGroup.cs)** *(П2)* — своя группа систем с таймером, запускает спавнер ровно **1 раз в секунду**.
* **[`WaveSpawnerSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/WaveSpawnerSystem.cs)** *(П2)* — читает `WavesBlob`, спавнит волны слизней по кругу через `BeginSimulationEntityCommandBufferSystem` и `Unity.Mathematics.Random`.
* **[`PlayerTowerControlSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/PlayerTowerControlSystem.cs)** *(П5)* — читает `PlayerInputData` и двигает башню в пределах арены (`-40..40`).
* **[`FlowFieldSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/FlowFieldSystem.cs)** *(П6)* — строит карту проходимости стен (`CheckBox`) и поле направлений (`10/14`) к текущей клетке башни.
* **[`SlimeMovementSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/SlimeMovementSystem.cs)** *(П3 + П4 + П6)* — параллельный `IJobEntity` для `SlimeMoveState`: читает направление из Flow Field, пускает `CollisionWorld.CastRay` и переключает в `SlimeAttackState` у башни.
* **[`SlimeAttackSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/SlimeAttackSystem.cs)** *(П6)* — параллельный `IJobEntity` для `SlimeAttackState`: пульсирует у башни и возвращает в `SlimeMoveState`, если башня отъехала.
* **[`StateMachineUtility.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/StateMachineUtility.cs)** *(П6)* — Burst-утилита `SwitchState<TFrom, TTo>`.
* **[`TowerDefenseSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/TowerDefenseSystem.cs)** *(П3)* — параллельный `IJobEntity`, наносит урон всем живым слизням в радиусе атаки башни.
* **[`TowerDamageBufferSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/TowerDamageBufferSystem.cs)** *(П2)* — суммирует элементы `DynamicBuffer<DamageBufferElement>` башни, списывает здоровье и очищает буфер.
* **[`SlimeHealthSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/SlimeHealthSystem.cs)** *(П3)* — параллельный `IJobEntity` проверяет `health.Current <= 0`, включает `DeadTag` и удаляет сущность через `EndSimulationEntityCommandBufferSystem.AsParallelWriter()`.
* **[`PhysicsEventsSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/PhysicsEventsSystem.cs)** *(П4)* — `ICollisionEventsJob`, обрабатывает прямые столкновения башни и слизней.
* **[`FindNearestSlimeSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/FindNearestSlimeSystem.cs)** *(П5)* — Burst-система, раз в 0.15 сек ищет ближайшего слизня и пишет результат в `NearestSlimeInfo`.
* **[`WaveNotificationSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/WaveNotificationSystem.cs)** *(П5)* — система без Burst, при смене волны вызывает C#-событие `GameEvents.TriggerWaveCompleted`.

### Папка `Assets/Scripts/UI/` (Классический мир `GameObject` / `MonoBehaviour`)
* **[`PlayerInputController.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/UI/PlayerInputController.cs)** *(П5)* — читает WASD/стрелки (`InputSystem`) и пишет вектор в `PlayerInputData`.
* **[`GameEvents.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/UI/GameEvents.cs)** *(П5)* — статический мост для редких событий (`OnWaveCompleted`).
* **[`SlimeSwarmHUD.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/UI/SlimeSwarmHUD.cs)** *(П5 + П6)* — строит `Canvas` в левом верхнем углу, отображает FPS, волну, количество слизней, состояния (`Движ. / Атака`), HP башни, ближайшего слизня, баннер события и кнопку очистки роя.

---

## 3. Доп. информация, которой не было в прошлых файлах (очень помогает на защите)

### А. В каком порядке выполняются системы в каждом кадре?
```text
1. [MonoBehaviour Update]
   PlayerInputController ──► пишет вектор WASD в синглтон PlayerInputData

2. [FixedStepSimulationSystemGroup → PhysicsSystemGroup]
   PhysicsSimulationGroup ──► считает столкновения
   PhysicsEventsSystem    ──► ICollisionEventsJob (урон при ударе о башню)

3. [SimulationSystemGroup]
   BeginSimulationECB     ──► реально создает слизней, заказанных спавнером
   WaveSystemGroup (1 Гц) ──► WaveSpawnerSystem (раз в секунду спавнит волну)
   PlayerTowerControlSys  ──► двигает башню по PlayerInputData
   FlowFieldSystem        ──► если башня сменила клетку, перестраивает Flow Field
   SlimeMovementSystem    ──► двигает SlimeMoveState по Flow Field + CastRay (Move → Attack)
   SlimeAttackSystem      ──► пульсирует SlimeAttackState (Attack → Move, если башня уехала)
   TowerDefenseSystem     ──► наносит урон слизням в радиусе башни
   SlimeHealthSystem      ──► помечает мертвых (HP <= 0) на удаление в EndSimulationECB
   FindNearestSlimeSystem ──► раз в 0.15с ищет ближайшего слизня для HUD
   WaveNotificationSystem ──► если волна сменилась, дергает GameEvents.OnWaveCompleted
   EndSimulationECB       ──► реально удаляет погибших слизней в конце кадра
```
Если препод спросит *«почему `PlayerTowerControlSystem` идёт `[UpdateBefore(typeof(FlowFieldSystem))]`, а `FlowFieldSystem` — `[UpdateBefore(typeof(SlimeMovementSystem))]`?»* — ответ простой: сначала башня сдвинулась → потом поле направлений обновилось под новую позицию башни → потом слизни пошли по свежему полю в том же кадре, без задержки на 1 кадр!

### Б. Жизненный цикл одного слизня (от рождения до смерти)
1. **Спавн:** `WaveSpawnerSystem` берёт префаб из `PrefabHolder` и заказывает `ecb.Instantiate` с координатами на окружности радиусом `45 м` (из `RandomHolder`). При рождении включён `SlimeMoveState = true`, `SlimeAttackState = false`, `DeadTag = false`.
2. **Движение:** `SlimeMovementJob` каждый кадр переводит позицию слизня в клетку `40×40`, берёт стрелку из `FlowFieldCells`, пускает `CastRay` вперёд и двигает слизня в обход 4 стен.
3. **Атака:** когда расстояние до башни `<= 3.5 м`, слизень переключается в `SlimeAttackState` (начинает пульсировать). Если башню увезти WASD дальше `4.3 м`, снова возвращается в `SlimeMoveState`.
4. **Урон и гибель:** башня бьёт слизня по радиусу (`TowerDefenseSystem`), либо он разбивается при прямом контакте с коллайдером башни (`PhysicsEventsSystem`). Когда `HealthComponent.Current <= 0`, `SlimeHealthSystem` включает `DeadTag` и удаляет его через `EndSimulationEntityCommandBufferSystem`.

### В. Таблица физических слоёв (почему нет лагов даже на слабом ПК)
| Слой | Имя | `providesContacts` | С кем сталкивается | Зачем так |
|---|---|---|---|---|
| **6** | `Tower` | **`true`** | Только `Slime` (7) | Ловит удары слизней в `ICollisionEventsJob` |
| **7** | `Slime` | `false` | Только `Tower` (6) | Слизни не трутся друг о друга — минус 99% нагрузки физики |
| **8** | `Obstacle` | `false` | Только `CheckBox` из `FlowFieldSystem` | 4 стены для построения карты проходимости |

### Г. Какие проблемы мы решили по ходу (если препод спросит «с чем столкнулся?»)
1. **Просадка FPS на физике:** изначально у всех слизней стояло `providesContacts = true`, дефолтный слой и меш сферы (760 треугольников) с тенями — физика считала десятки тысяч контактов слизень-слизень, а видеокарта рисовала миллионы треугольников. Перевели слизней на кубы (12 треугольников), отключили тени, оставили `providesContacts` только на башне и настроили слои — FPS вырос до **~145 FPS**.
2. **Блокировка главного потока (`state.Dependency.Complete()`):** раньше `SlimeHealthSystem` создавал свой `EntityCommandBuffer` и вызывал `Complete()` каждый кадр, тормозя все потоки. Переход на системный `EndSimulationEntityCommandBufferSystem` убрал эту паузу.
3. **Новый Input System в Unity 6:** старый `Input.GetAxisRaw` падал с `InvalidOperationException`, потому что в проекте активен новый пакет `com.unity.inputsystem`. Перевели `PlayerInputController` на `Keyboard.current`.
4. **Размытый HUD на экране 21:9:** `CanvasScaler` в режиме `ScaleWithScreenSize` сжимал шрифт на невысоком окне `Game View` и мылил текст. Переключили на `ConstantPixelSize` + `canvas.pixelPerfect = true` — шрифт стал 1:1 идеально чётким.
