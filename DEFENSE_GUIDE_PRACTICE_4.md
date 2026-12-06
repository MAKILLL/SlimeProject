# Подробная и простая шпаргалка — Практика №4 (Физика в DOTS / Unity Physics)

---

## 1. Теория совсем простыми словами (как это представить в голове)

### Зачем вообще нужен отдельный `Unity Physics`, если в Unity уже есть физика?
* Обычная физика Unity (**PhysX**) работает с `GameObject` и `MonoBehaviour`. Она хранит внутри себя скрытую память на C++ и постоянно синхронизируется с объектами в главном потоке. Для 50 объектов это норм, а для 2 000–10 000 сущностей в DOTS это тормозит.
* **Unity Physics** — это физика, написанная специально под DOTS. Она **не хранит скрытое состояние между кадрами (stateless)**: все данные (где тело, куда летит, какая масса и коллайдер) лежат прямо в обычных ECS-компонентах. Из-за этого движок может считать физику в **Burst** и **сразу на всех ядрах процессора**.

### Главные понятия (что есть что)
* **`PhysicsStep`** — «пульт управления физикой» на сабсцене. Без него физический мир в DOTS не настроен. В нём задаётся:
  * какой движок крутим (`SimulationType = UnityPhysics`),
  * гравитация (`(0, -9.81, 0)`),
  * многопоточность (`MultiThreaded = true`),
  * точность расчёта столкновений (`SolverIterationCount = 1` — нам достаточно 1 итерации, т.к. у нас не башня из кубиков, а просто фиксация удара).
* **Как обычный объект становится физическим Entity?**  
  Вешаем на обычный GameObject в сабсцене стандартные `Collider` и `Rigidbody`. Когда сабсцена запекается (Baking), Unity сама превращает их в ECS-компоненты:
  * `PhysicsCollider` — форма и слои столкновений,
  * `PhysicsMass` — масса и инерция,
  * `PhysicsVelocity` — линейная и угловая скорость.
* **Почему нельзя просто поставить галочки `Freeze Rotation` в `Rigidbody`?**  
  В DOTS эти галочки не запекаются автоматически. Если нужно запретить телу физически заваливаться по осям X и Z, вручную обнуляют `InverseInertia.x = 0` и `InverseInertia.z = 0` в компоненте `PhysicsMass` (нулевая обратная инерция = бесконечное сопротивление повороту по этой оси).
* **Слои в DOTS — `CollisionFilter` (вместо таблицы галочек Layer Collision Matrix):**  
  В обычной Unity есть общая таблица, кто с кем сталкивается. В DOTS у **каждого коллайдера и каждого луча** есть своя маленькая структура `CollisionFilter` из 3 полей:
  1. `BelongsTo` — *«кто я»* (битовая маска слоёв, к которым относится этот объект; `1u << 7` означает 7-й слой).
  2. `CollidesWith` — *«с кем я сталкиваюсь»* (битовая маска; `1u << 6` означает «сталкиваюсь только с 6-м слоем»).
  3. `GroupIndex` — *«особое правило»*:
     * если `0` — правило выключено, работают обычные маски `BelongsTo` и `CollidesWith`;
     * если у двух объектов одинаковый `GroupIndex > 0` — они **всегда** сталкиваются (даже если маски запрещают);
     * если одинаковый `GroupIndex < 0` — **никогда** не сталкиваются (даже если маски разрешают).
* **`PhysicsWorldSingleton` и `CollisionWorld`:**  
  `PhysicsWorldSingleton` — это системный синглтон, в котором лежит весь физический мир. Из него мы достаём `CollisionWorld` — это «карта всех коллайдеров», по которой можно пускать лучи (`CastRay`), проверять сферы (`OverlapSphere`) и кубы (`CheckBox`, `BoxCast`).
* **`SimulationSingleton` и `ICollisionEventsJob`:**  
  В DOTS нет методов `OnCollisionEnter / OnCollisionStay / OnCollisionExit`, потому что нет `MonoBehaviour`. Вместо них физический движок за один шаг собирает список всех случившихся соприкосновений в `SimulationSingleton` и отдаёт их в специальный джоб **`ICollisionEventsJob`**.
  * Разделения на Enter/Stay/Exit нет — джоб просто говорит: *«на этом шаге физики EntityA и EntityB пересеклись»*.
* **`Provides Contacts` (галочка на коллайдере):**  
  По умолчанию Unity Physics экономит ресурсы и **не создаёт** события столкновений для всех объектов подряд. Чтобы столкновение двух тел попало в `ICollisionEventsJob`, галочка `Provides Contacts` должна быть включена **хотя бы у одного из них** (у нас она включена только на башне, а на слизнях выключена — чтобы слизни не спамили событиями друг с другом).

---

## 2. Куда тыкать в проекте (Карта файлов)

| Что спрашивает препод | Какой файл открыть | Что показать |
|---|---|---|
| **«Где настроен физический мир и коллайдеры?»** | [`Assets/Editor/SlimeSceneAutoSetup.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Editor/SlimeSceneAutoSetup.cs) | `PhysicsStepAuthoring` (строки 42–48), башня с `providesContacts = true` (строки 62–79), префаб слизня со слоями (строки 166–182) |
| **«Покажи Raycast / метод `CollisionWorld` внутри `IJobEntity`»** | [`Assets/Scripts/Systems/SlimeMovementSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/SlimeMovementSystem.cs) | `SlimeMovementSystem.OnUpdate` берёт `CollisionWorld` и передаёт в `SlimeMovementJob`, там вызывается `CollisionWorld.CastRay(...)` |
| **«Покажи `ICollisionEventsJob`»** | [`Assets/Scripts/Systems/PhysicsEventsSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/PhysicsEventsSystem.cs) | `PhysicsEventsSystem` планирует `SlimeCollisionEventJob : ICollisionEventsJob` |

---

## 3. Подробный разбор кода: «Препод ткнул в строчку — что отвечать»

### Файл 1: `SlimeMovementSystem.cs` (Raycast внутри параллельного `IJobEntity`)

**Как это работает по шагам:**
1. В `OnCreate` пишем `state.RequireForUpdate<PhysicsWorldSingleton>();` — система не запустится, пока не появится физический мир.
2. В `OnUpdate` достаём карту коллайдеров:
   ```csharp
   CollisionWorld collisionWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
   ```
3. Задаём фильтр для луча:
   ```csharp
   CollisionFilter rayFilter = new CollisionFilter
   {
       BelongsTo = 1u << 7,    // луч от слизня (слой 7)
       CollidesWith = 1u << 6, // ищем только башню (слой 6)
       GroupIndex = 0
   };
   ```
   *Зачем фильтр, а не `CollisionFilter.Default`?* Если оставить `Default`, каждый из сотен слизней будет проверять лучом всех остальных слизней вокруг — это лишняя нагрузка. С фильтром `1u << 6` луч проверяет только башню.
4. Передаём `CollisionWorld` в джоб с пометкой `[ReadOnly]`:
   ```csharp
   [ReadOnly] public CollisionWorld CollisionWorld;
   ```
   *Зачем `[ReadOnly]`?* Джоб запускается параллельно (`ScheduleParallel`) на всех ядрах. Пометка `[ReadOnly]` гарантирует Unity, что потоки только **читают** физический мир (пускают лучи) и ничего в нём не ломают. Без `[ReadOnly]` Unity выдаст ошибку безопасности.
5. Внутри `Execute` каждого слизня:
   ```csharp
   RaycastInput rayInput = new RaycastInput
   {
       Start = transform.Position + new float3(0f, 0.4f, 0f),
       End = transform.Position + new float3(0f, 0.4f, 0f) + direction * 1.5f,
       Filter = RayFilter
   };
   bool hitTower = CollisionWorld.CastRay(rayInput, out RaycastHit hit);
   ```
   *Что делает?* Выпускает луч из точки чуть выше пола (`y + 0.4`) на 1.5 метра вперёд по направлению движения. `hit.Fraction` — это доля длины луча от `0` до `1`, где произошло попадание. Если `!hitTower || hit.Fraction > 0.25f` — значит вплотную перед носом преграды нет, можно идти дальше.

---

### Файл 2: `PhysicsEventsSystem.cs` (Обработка столкновений `ICollisionEventsJob`)

**Как это работает по шагам:**
1. Атрибуты над системой:
   ```csharp
   [UpdateInGroup(typeof(PhysicsSystemGroup))]
   [UpdateAfter(typeof(PhysicsSimulationGroup))]
   ```
   *Зачем?* Чтобы наша система запускалась внутри группы физики **сразу после** того, как физика просчитала все столкновения за этот тик.
2. В `OnUpdate`:
   ```csharp
   var simulation = SystemAPI.GetSingleton<SimulationSingleton>();
   var job = new SlimeCollisionEventJob
   {
       TowerLookup = SystemAPI.GetComponentLookup<TowerComponent>(false),
       SlimeLookup = SystemAPI.GetComponentLookup<SlimeTag>(true),
       HealthLookup = SystemAPI.GetComponentLookup<HealthComponent>(false)
   };
   state.Dependency = job.Schedule(simulation, state.Dependency);
   ```
   *Что за `true` и `false` в `GetComponentLookup`?*
   * `true` = только чтение (`SlimeTag` мы только проверяем, есть ли он).
   * `false` = чтение и запись (`TowerComponent` и `HealthComponent` мы меняем — вычитаем HP).
   * Почему `job.Schedule(simulation, ...)`? Потому что события столкновений лежат внутри `SimulationSingleton`.
3. Внутри `SlimeCollisionEventJob.Execute(CollisionEvent collisionEvent)`:
   ```csharp
   Entity a = collisionEvent.EntityA;
   Entity b = collisionEvent.EntityB;

   if (TowerLookup.HasComponent(a) && SlimeLookup.HasComponent(b))
       ApplyDamage(a, b);
   else if (TowerLookup.HasComponent(b) && SlimeLookup.HasComponent(a))
       ApplyDamage(b, a);
   ```
   *Зачем два `if` в обе стороны?* Физический движок не обещает, что башня всегда будет `EntityA`, а слизень `EntityB`. Может прийти `(Башня, Слизень)`, а может `(Слизень, Башня)`. Поэтому проверяем оба порядка.
4. Внутри `ApplyDamage`:
   * У башни вычитаем 5 HP (`math.max(0f, ...)` чтобы здоровье не ушло в минус).
   * У слизня ставим `Current = 0f` (и в конце кадра его удалит `SlimeHealthSystem`).

---

## 4. Короткие ответы на каверзные вопросы препода
* **«Почему ты в `SlimeCollisionEventJob` меняешь `HealthLookup` напрямую, а не через `EntityCommandBuffer`?»**  
  Потому что `ICollisionEventsJob` всегда выполняется **в одном потоке** (однопоточный джоб). Два потока одновременно в одну сущность записать не могут, поэтому гонки данных нет и `ECB` не нужен.
* **«Почему у слизней `providesContacts = false`, а столкновения всё равно ловятся?»**  
  В Unity Physics достаточно включить `providesContacts = true` **на одном** из двух сталкивающихся объектов (у нас — на башне). Если включить на всех слизнях, они начнут плодить лишние события друг с другом и сажать FPS.
* **«Зачем ты убрал коллайдер с пола `ArenaPlane` и настроил слои?»**  
  Слизни двигаются по плоскости `y = 0` кинематически. Если оставить им коллизии с полом и друг с другом, физика будет впустую считать тысячи контактов каждый кадр. А со слоями слизни контактируют только с башней.
