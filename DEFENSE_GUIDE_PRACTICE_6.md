# Подробная и простая шпаргалка — Практика №6 (Поиск пути Flow Field и State Machine)

---

## 1. Теория совсем простыми словами (как это представить в голове)

### Часть А: Поиск пути в DOTS (Навигационная сетка, Flow Field и A\*)

* **Почему нельзя просто повесить `NavMeshAgent`?**  
  Потому что `NavMeshAgent` — это классический C#-класс (`MonoBehaviour`), он работает только с `GameObject` и не дружит с `Entity`, Burst и многопоточностью. Поэтому в DOTS навигацию делают на структурах и сетках.
* **Что такое навигационная сетка (Grid)?**  
  Мы мысленно расчерчиваем арену в клеточку (как тетрадный лист, у нас `40 × 40` клеток по `2.5 м`).
  1. Сначала проверяем каждую клетку: **можно ли по ней ходить?** В DOTS это делают физическим запросом `CollisionWorld.CheckBox` из центра клетки — если там стена, помечаем клетку как непроходимую (`0`).
  2. (При необходимости) можно проверять и переходы между соседними клетками через `BoxCast`, если между двумя пустыми клетками стоит тонкий забор.
* **Что такое «цена перехода» (10 и 14)?**  
  Из клетки можно шагнуть в 4 прямых соседа и 4 диагональных. Если сторона клетки = `1`, то шаг по прямой имеет длину `1`, а по диагонали — $\sqrt{2} \approx 1.41$. Чтобы не возиться с дробями `float`, всё умножают на `10` и получают целые числа: **прямо = `10`**, **по диагонали = `14`**.  
  *(А если на карте есть болото, ему можно просто поставить цену, например, `20` — и агенты сами начнут его обходить.)*

#### Два главных алгоритма: **Flow Field** vs **A\***

| | **Flow Field (Поле направлений)** — *выбрали мы* | **A\* (А-звёздочка)** |
|---|---|---|
| **Как представить** | Как **указатели на дорогах** по всему городу: на каждом перекрёстке стоит стрелка «куда идти к центру». Любой прохожий просто смотрит на стрелку под ногами и идёт туда | Как **навигатор в телефоне**: строит личный маршрут из конкретной точки А в конкретную точку Б для одного водителя |
| **Как считает** | Ставит в клетке цели стоимость `0` и пускает «волну» во все стороны. Когда каждая клетка узнала свою цену до цели, в ней сохраняется стрелка в сторону самого «дешёвого» соседа | Идёт от старта к финишу, выбирая клетки с минимальной оценкой $F = G + H$, где $G$ — уже пройденный путь, а $H$ — примерное расстояние до финиша по прямой без учёта стен |
| **Когда лучше** | **Много агентов идут к одной общей цели** (как наши сотни слизней к одной башне). Посчитали поле **1 раз** — и все 1 000 агентов читают направление за **O(1)** | **Много разных целей** (например, в стратегии каждый юнит идёт в свою точку карты). Для Flow Field пришлось бы строить отдельное поле для каждой цели |

*Формулы эвристики $H$ в A\* (если препод спросит для теории):*
* Для 4 направлений (только прямо): $H = dx + dz$
* Для 8 направлений (прямо + диагональ): $H = 1.4 \cdot \min(dx, dz) + 1 \cdot (\max(dx, dz) - \min(dx, dz))$

---

### Часть Б: State Machine (Машина состояний) в DOTS

* **Как это делают в обычном ООП (и почему так нельзя в DOTS)?**  
  В обычном C# делают абстрактный класс `State` и наследников `MoveState`, `AttackState`. В DOTS классы и наследование в компонентах запрещены (не будет Burst и кэш-локальности).
* **Как правильно делают в ECS?**  
  Каждое состояние — это пустой **выключаемый компонент-тег (`IEnableableComponent`)**:
  * `SlimeMoveState` — состояние движения,
  * `SlimeAttackState` — состояние атаки.
  На каждого слизня при спавне добавляются **сразу оба тега**, но **включён одновременно только один** — он и есть текущее состояние (`CurrentState`).
* **Почему это круче, чем `AddComponent` / `RemoveComponent`?**  
  Если добавлять и удалять компоненты, происходит **структурное изменение** — сущность физически копируется в другой чанк памяти, это медленно и требует `EntityCommandBuffer`.  
  А `IEnableableComponent` просто переключает **1 битик** в битовой маске чанка — мгновенно и без перемещения сущности!
* **Почему это лучше, чем один большой `switch/case`?**  
  1. У каждого состояния своя отдельная простая система (`SlimeMovementSystem` и `SlimeAttackSystem`) — код чище и проще.
  2. Теги состояний можно **переиспользовать**: например, повесить один и тот же тег `AttackState` на зомби и скелета, а в системах фильтровать `(AttackState, ZombieTag)` и `(AttackState, SkeletonTag)`.

---

## 2. Куда тыкать в проекте (Карта файлов)

| Что просит показать препод | Файл | Что внутри |
|---|---|---|
| **Поиск пути (Flow Field)** | [`Systems/FlowFieldSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/FlowFieldSystem.cs) | Сканирование 4 стен через `CheckBox`, волновой расчёт `10/14`, заполнение векторов `Direction` |
| **Компоненты сетки и теги состояний** | [`Components/SlimeComponents.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Components/SlimeComponents.cs) | `FlowFieldData`, `FlowFieldCell`, `IStateTag`, `SlimeMoveState`, `SlimeAttackState` |
| **Начальное состояние при спавне** | [`Authoring/SlimeAuthoring.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Authoring/SlimeAuthoring.cs) | Включаем `SlimeMoveState = true`, выключаем `SlimeAttackState = false` |
| **Утилита смены состояния** | [`Systems/StateMachineUtility.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/StateMachineUtility.cs) | Метод `SwitchState` (`from = false; to = true`) |
| **Состояние 1 — Движение** | [`Systems/SlimeMovementSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/SlimeMovementSystem.cs) | Идёт по вектору из `FlowFieldCells`, у башни переключает в `SlimeAttackState` |
| **Состояние 2 — Атака** | [`Systems/SlimeAttackSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/SlimeAttackSystem.cs) | Пульсирует у башни; если башня уехала (WASD) — возвращает в `SlimeMoveState` |

---

## 3. Подробный разбор кода: «Препод ткнул в строчку — что отвечать»

### Файл 1: `FlowFieldSystem.cs` (Поиск пути)

1. **Хранение сетки (`OnCreate`):**
   * Создаём одну сущность-синглтон с `FlowFieldData` (размеры `40×40`, размер клетки `2.5 м`) и `DynamicBuffer<FlowFieldCell>` на 1 600 ячеек.
   * *Почему `DynamicBuffer`, а не `NativeArray` в поле системы?* Буфер живёт на сущности в ECS-мире — Unity сама освобождает его память при выгрузке мира, нет риска утечек памяти.
2. **Сканирование стен (`BuildWalkabilityGrid`):**
   ```csharp
   bool blocked = collisionWorld.CheckBox(center, quaternion.identity, boxHalfExtents, obstacleFilter);
   ```
   *Что делает?* Для центра каждой клетки проверяем кубом, задевает ли он стену со слоя `Obstacle` (слой 8). Если да — пишем `IsWalkable = 0`. Выполняется **один раз**, потому что стены не двигаются.
3. **Защита от лишних пересчётов (`OnUpdate`):**
   ```csharp
   if (targetCell.x == gridData.ValueRO.LastTargetCell.x &&
       targetCell.y == gridData.ValueRO.LastTargetCell.y)
       return;
   ```
   *Зачем?* Если башня стоит на месте (или чуть сдвинулась внутри той же клетки), поле направлений **не пересчитывается вообще** — 0 нагрузки на CPU. Как только ты клавишами WASD увёл башню в соседнюю клетку — поле мгновенно перестраивается.
4. **Волновой расчёт стоимостей (`BuildFlowField`):**
   * Заполняем массив `costs` значением `int.MaxValue` («бесконечность»), клетке башни ставим `0` и кладём её в очередь `NativeQueue<int2>`.
   * Пока очередь не пуста — достаём клетку и смотрим её 8 соседей:
     * пропускаем, если вышли за край сетки или сосед — стена (`IsWalkable == 0`);
     * **проверка углов:**
       ```csharp
       if (isDiag && (cells[cur.y * data.GridWidth + nx].IsWalkable == 0 ||
                      cells[nz * data.GridWidth + cur.x].IsWalkable == 0))
           continue;
       ```
       *Зачем?* Чтобы слизни не пытались пройти по диагонали сквозь угол стены.
     * считаем `newCost = curCost + (isDiag ? 14 : 10)`. Если нашли путь дешевле — обновляем `costs[nIdx]` и кладём соседа в очередь.
5. **Расчёт стрелок `Direction` (второй цикл):**
   * Для каждой проходимой клетки смотрим её 8 соседей, находим соседа с **самой маленькой ценой `costs`** (он ближе всего к башне) и записываем нормализованный вектор к нему в `cell.Direction`.

---

### Файл 2: `SlimeMovementSystem.cs` и `SlimeAttackSystem.cs` (State Machine)

* **Как система узнаёт, что надо обрабатывать только нужное состояние?**  
  В `SlimeMovementJob.Execute` есть параметр **`EnabledRefRW<SlimeMoveState> moveState`**. В DOTS это автоматически означает: *«бери только те сущности, у которых `SlimeMoveState` сейчас **включён**»*.  
  Точно так же в `SlimeAttackJob.Execute` стоит **`EnabledRefRW<SlimeAttackState> attackState`** — джоб берёт только атакующих.
* **Переход `Move → Attack` (в `SlimeMovementJob`):**
  ```csharp
  if (distanceSq <= movement.AttackRange * movement.AttackRange)
  {
      var attackState = AttackStateLookup.GetEnabledRefRW<SlimeAttackState>(entity);
      StateMachineUtility.SwitchState(moveState, attackState);
      return;
  }
  ```
  Подошли к башне → через `AttackStateLookup` берём переключатель состояния атаки для этого слизня → `SwitchState` ставит `moveState = false` и `attackState = true`.
* **Переход `Attack → Move` (в `SlimeAttackJob`):**
  ```csharp
  float disengageRange = movement.AttackRange + 0.8f;
  if (distanceSq > disengageRange * disengageRange)
  {
      transform.Scale = 1f;
      var moveState = MoveStateLookup.GetEnabledRefRW<SlimeMoveState>(entity);
      StateMachineUtility.SwitchState(attackState, moveState);
      return;
  }
  ```
  *Зачем `+ 0.8f`?* Чтобы на самой границе радиуса слизень не дёргался туда-сюда между состояниями каждый кадр (гистерезис). Если башня реально отъехала — возвращаем нормальный размер и переключаем обратно в `SlimeMoveState`.
* **Зачем `[NativeDisableParallelForRestriction]` на `AttackStateLookup` и `MoveStateLookup`?**  
  По умолчанию Unity запрещает писать в `ComponentLookup` внутри параллельного `IJobEntity`, чтобы два потока случайно не записали в одну и ту же сущность. У нас каждый поток меняет состояние **строго у своей сущности `entity`**, поэтому гонки данных нет — этим атрибутом мы сообщаем Unity, что так делать безопасно.
* **Откуда слизень берёт направление в `SlimeMovementJob`?**
  ```csharp
  int2 cell = FlowFieldSystem.WorldToCell(transform.Position, in GridData);
  float2 flowDir = FlowFieldCells[cell.y * GridData.GridWidth + cell.x].Direction;
  ```
  За **1 операцию (O(1))** переводит свою позицию в индекс клетки и берёт готовую стрелку из Flow Field. Если слизень уже в клетке самой башни (`flowDir == 0`) — просто идёт напрямую на `TargetPosition`.

---

## 4. Как красиво показать 6-ю практику на защите
1. Запусти Play Mode — сразу видно, как слизни **обтекают 4 стены** по Flow Field (не бьются лбом в стены).
2. Покажи в HUD жёлтую строку **`Состояния: Движ. X | Атака Y`** — видно, как число атакующих растёт, когда слизни доходят до башни, и они начинают пульсировать.
3. Подвигай башню кнопками **WASD** — Flow Field сам перестроится под новую позицию, а атакующие слизни перескочат обратно в `Движ.` и побегут за башней в обход стен!
