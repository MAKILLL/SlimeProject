# Подробная и простая шпаргалка — Практика №5 (Взаимодействие `Entity` и `GameObject`)

---

## 1. Теория совсем простыми словами (как это представить в голове)

### В чём вообще проблема?
В проекте на DOTS одновременно живут **два разных мира**:
1. **Мир `GameObject` (`MonoBehaviour`)** — обычные объекты Unity. Они лежат в управляемой памяти C# (Managed Heap), за ними убирает сборщик мусора (GC). Здесь удобно делать **UI, чтение клавиатуры/мыши, меню, звук**.
2. **Мир `Entity` (ECS)** — чистые структуры данных (`IComponentData`), плотно уложенные в памяти (чанки). Их обрабатывают **Burst-компилятор** и **многопоточные джобы**. Здесь живут тысячи врагов, пули, физика.

Они изолированы: `Entity` не знает про кнопки и экран, а `UI` не видит напрямую, сколько здоровья у слизней. Чтобы игра работала, мирам нужно **обмениваться данными**.

### Два основных способа связать миры (и когда какой выбрать)

| Способ | Как работает | Плюсы и минусы | Когда использовать |
|---|---|---|---|
| **1. Из ECS-системы дёрнуть класс (`MonoBehaviour` / C#-событие)** | Система напрямую обращается к обычному C#-классу или вызывает `Action` | **Минус:** на этой системе сразу **нельзя включить `[BurstCompile]`** и `Jobs`. Каждый переход из неуправляемого кода в C# стоит времени | Только для **редких событий** (смена волны, победа, получение ачивки) — когда событие случается 1 раз в несколько секунд/минут |
| **2. Из `MonoBehaviour` обратиться к миру `Entity` через `EntityManager`** | Обычный скрипт берёт `World.DefaultGameObjectInjectionWorld.EntityManager` и читает/пишет ECS-компонент (обычно синглтон) | **Плюс:** вся тяжёлая логика остаётся в ECS с **Burst** и **Jobs**. `MonoBehaviour` только кладёт входные данные или забирает готовый ответ | Для **частого обмена**: ввод игрока каждый кадр, отображение статистики в HUD |

### Главное правило, которое очень любят преподаватели:
> **Не переноси тяжёлые циклы по `Entity` в `MonoBehaviour`!**  
> Если нужно найти ближайшего врага из 1 000 слизней и показать его HP в UI — **искать нужно в Burst-системе внутри ECS**, а в `MonoBehaviour` передать уже готовое число через синглтон.

---

## 2. Куда тыкать в проекте (Карта файлов)

По заданию нужно было сделать **минимум 2 сценария** и **обосновать выбор** для каждого. У нас сделано **3 понятных сценария** (все 3 прямо видны на экране во время игры):

| № | Сценарий | Откуда → Куда | Какие файлы открыть |
|---|---|---|---|
| **1** | **Управление башней (WASD)** | `GameObject → Entity` | [`UI/PlayerInputController.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/UI/PlayerInputController.cs) и [`Systems/PlayerTowerControlSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/PlayerTowerControlSystem.cs) |
| **2** | **Ближайший слизень в HUD** | `Entity → GameObject` (тяжёлая выборка) | [`Systems/FindNearestSlimeSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/FindNearestSlimeSystem.cs) и [`UI/SlimeSwarmHUD.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/UI/SlimeSwarmHUD.cs) |
| **3** | **Уведомление о новой волне** | `Entity → GameObject` (редкое событие) | [`Systems/WaveNotificationSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/WaveNotificationSystem.cs) и [`UI/GameEvents.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/UI/GameEvents.cs) |

---

## 3. Подробный разбор каждого сценария («Препод ткнул в строчку»)

### Сценарий 1: Управление башней с клавиатуры (`GameObject → Entity`)

**Как объяснить суть:**  
Нажатия клавиш WASD приходят в обычный мир Unity (`InputSystem`), а сама башня — это `Entity`. Поэтому обычный `MonoBehaviour` (`PlayerInputController`) просто считывает кнопки, превращает их в вектор `float3` и кладёт в синглтон-«почтовый ящик» `PlayerInputData`. А быстрая Burst-система `PlayerTowerControlSystem` забирает этот вектор и двигает башню.

**Обоснование выбора:**  
Мы не пишем движение башни в `MonoBehaviour`, а только передаём туда чистые данные ввода. Благодаря этому вся игровая логика остаётся в Burst-системе.

**Ключевые строчки (`PlayerInputController.cs`):**
* **`var world = World.DefaultGameObjectInjectionWorld;`** — получаем главный мир ECS из обычного скрипта.
* **`_em = world.EntityManager;`** — менеджер, через который снаружи можно создавать сущности, читать и менять их компоненты.
* **`_inputQuery = _em.CreateEntityQuery(typeof(PlayerInputData));`** — запрос, который ищет сущность-синглтон с компонентом ввода. Если её ещё нет — создаём (`_em.CreateEntity`).
* **`float3 dir = math.normalizesafe(new float3(h, 0f, v));`** — делаем длину вектора равной `1`, чтобы при нажатии W+D по диагонали башня не ехала в 1.4 раза быстрее. `safe` нужен, чтобы при `(0, 0, 0)` не получить ошибку деления на ноль (`NaN`).
* **`_em.SetComponentData(inputEntity, new PlayerInputData { MoveDirection = dir });`** — записываем вектор в мир ECS.

**Ключевые строчки (`PlayerTowerControlSystem.cs`):**
* **`float3 dir = SystemAPI.GetSingleton<PlayerInputData>().MoveDirection;`** — читаем то, что положил `MonoBehaviour`.
* **`newPos.x = math.clamp(newPos.x, -40f, 40f);`** — ограничиваем координаты, чтобы башня не уехала с арены.

---

### Сценарий 2: Поиск ближайшего слизня для HUD (`Entity → GameObject`)

**Как объяснить суть:**  
В HUD нужно вывести дистанцию и HP ближайшего к башне слизня. Вместо того чтобы перебирать сотни слизней в `SlimeSwarmHUD.Update()`, это делает Burst-система `FindNearestSlimeSystem`, а готовый ответ (`Distance`, `Health`, `HasTarget` — всего 12 байт) кладёт в синглтон `NearestSlimeInfo`. HUD просто читает этот один синглтон.

**Обоснование выбора:**  
Если делать поиск в `MonoBehaviour`, придётся копировать позиции всех сущностей в управляемую память и крутить медленный цикл без Burst. В нашем варианте вся тяжёлая работа идёт в Burst, а UI вообще не грузит процессор.

**Ключевые строчки (`FindNearestSlimeSystem.cs`):**
* **`_timer += SystemAPI.Time.DeltaTime; if (_timer < 0.15f) return;`** — обновляем поиск раз в 0.15 сек (как и HUD), чтобы не перебирать врагов впустую 140 раз в секунду.
* **`float distSq = math.distancesq(transform.ValueRO.Position, towerPos);`** — считаем **квадрат** расстояния вместо обычного расстояния. Корень (`sqrt`) — тяжёлая операция, поэтому сравниваем квадраты, а `math.sqrt(minDistSq)` вызываем **один раз** для уже найденного победителя.
* **`.WithAll<SlimeTag>().WithNone<DeadTag>()`** — ищем только среди живых слизней.

**Ключевые строчки (`SlimeSwarmHUD.cs`):**
* **`using var nearestData = _nearestQuery.ToComponentDataArray<NearestSlimeInfo>(Allocator.Temp);`** — забираем готовый результат из синглтона (`using` сам сразу освобождает временную память `Allocator.Temp`).

---

### Сценарий 3: Уведомление о начале новой волны (`Entity → GameObject`)

**Как объяснить суть:**  
Когда спавнер запускает следующую волну, он увеличивает `WavesHolder.CurrentWaveIndex`. Отдельная маленькая система `WaveNotificationSystem` (без `[BurstCompile]`) замечает это и вызывает обычное C#-событие `GameEvents.TriggerWaveCompleted(currentWave)`. HUD подписан на это событие и сразу обновляет голубую строчку `Событие: Волна N начата!`.

**Обоснование выбора:**  
Волна меняется **очень редко** (раз в 4–5 секунд). Поэтому отказ от Burst в этой крошечной системе вообще не влияет на FPS, зато архитектура чистая: событие вызывается ровно там, где оно произошло логически, а не проверяется костылями в `Update()` интерфейса.

**Ключевые строчки (`WaveNotificationSystem.cs`, `GameEvents.cs`, `SlimeSwarmHUD.cs`):**
* **Почему на `WaveNotificationSystem` нет `[BurstCompile]`?** Потому что Burst не умеет вызывать управляемые C#-делегаты (`Action<int>`).
* **`OnWaveCompleted?.Invoke(waveIndex);`** — знак `?.` проверяет, что на событие хоть кто-то подписан (иначе будет `NullReferenceException`).
* **В `SlimeSwarmHUD.cs`:** в `OnEnable` подписываемся (`+=`), в `OnDisable` отписываемся (`-=`), чтобы при уничтожении объекта не осталась «висячая» ссылка.

---

## 4. Как показать все 3 сценария вживую на защите
1. Нажимаешь **Play**.
2. Двигаешь башню кнопками **WASD** → показываешь **Сценарий 1** (`GameObject → Entity`).
3. Показываешь строку **«Ближайший слизень: X м (HP: Y)»** в HUD → **Сценарий 2** (Burst-расчёт → UI).
4. Показываешь голубую строку **«Событие: Волна N начата!»** → **Сценарий 3** (редкое C#-событие из ECS).
