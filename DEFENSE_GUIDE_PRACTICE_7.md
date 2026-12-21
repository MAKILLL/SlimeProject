# Подробная и простая шпаргалка — Практика №7 (Анимации `Entity` в DOTS)

---

## 1. Теория совсем простыми словами (как это представить в голове)

### Почему нельзя использовать обычный `Animator` в DOTS?
* `Animator`, `AnimatorController`, `AnimationClip` и `SkinnedMeshRenderer` — это **управляемые C#-классы** (`MonoBehaviour` / `UnityEngine.Object`). Они не работают с `Entity`, не компилируются в **Burst** и не могут выполняться в многопоточных **Jobs**.
* По ТЗ строго запрещены Managed-компоненты и гибридный подход (когда Entity просто двигает за собой GameObject с `Animator`). Вся логика анимации должна быть **на 100% в Burst и Jobs**.

### Что такое анимация с точки зрения данных?
* Если убрать всю обёртку Unity, анимационный клип — это просто **таблица ключевых кадров**: для каждого момента времени `Time` записаны локальная позиция (`LocalOffset`), поворот (`LocalRot`) и масштаб (`LocalScale`).
* Сама анимация во время игры не меняется (она статична), поэтому клипы идеально хранить в неизменяемом бинарном **`BlobAsset`**. Все 1 000 слизней одного префаба делят **одну общую ссылку** `BlobAssetReference` — память не дублируется!

### Как устроена анимация в Latios Framework (если препод спросит теорию из шпаргалки)
Даже если у нас собственная реализация (ТЗ прямо разрешает: *«допускается собственная реализация»*), полезно знать 5 терминов из лекции по Latios / Mecanim V2:
1. **`Optimize Game Objects`** (настройка импорта модели) — если выключена, каждая кость становится отдельной `Entity`. Если **включена**, отдельные `Entity` костей не создаются вообще — все матрицы костей лежат в одном `DynamicBuffer` на главном `Entity` (намного быстрее). Если всё-таки нужна одна реальная кость (например, рука под меч), её вытаскивают через **`Extra Transforms to Expose`**.
2. **Замена `SkinnedMeshRenderer` в Latios** — специальный шейдер в Shader Graph, который гнёт вершины прямо на GPU:
   * **`Latios Vertex Skinning`** — быстрее и ест меньше видеопамяти, но только до 4 костей на вершину и без blend-shapes.
   * **`Latios Deform`** — универсальный (работает со всем), но тяжелее по видеопамяти.
3. **`SmartBlobber`** — инструмент Latios, который сам запекает `Animator` + `AnimationClip` в `BlobAssetReference<SkeletonClipSetBlob>`.
4. **`OptimizedSkeletonAspect` + `SamplePose` + `EndSamplingAndSync`** — структура позы скелета: `SamplePose` записывает позу из клипа на нужном времени, а `EndSamplingAndSync` фиксирует и синхронизирует локальные и мировые трансформации костей.
5. **Инерционное смешивание (`StartNewInertialBlend` / `InertialBlend`)** — более продвинутый аналог `Lerp`: при переходе учитывает не только позу, но и **скорость движения костей** до перехода, плавно гася инерцию.

### Почему мы выбрали собственную чистую реализацию (обоснование для защиты)
1. **ТЗ прямо разрешает** собственную реализацию при соблюдении 3 условий: клипы + плавные переходы + 100% Burst и Jobs без Managed/GameObject.
2. **Архитектура повторяет структуру из шпаргалки:** клипы в `BlobAsset` (`AnimationClipsHolder`), состояние (`AnimationState`), переход (`AnimationTransition` с флагами `Active` и `NeedsStart`), утилита запуска перехода (`AnimationUtilities.StartAnimationTransition`) и параллельный джоб `AnimationPlayerJob : IJobEntity`.
3. **Огромный плюс для слабого ПК:** нет тяжёлых внешних GitHub-зависимостей (Latios требует `Entities 1.4.8` и `Burst 1.8.30`, 4 `Scripting Define Symbols`, свой `LatiosBootstrap` и `Shader Graph`). Наш проект работает **офлайн** на любом университетском компьютере при **140–250 FPS**, и каждую строчку легко объяснить.

---

## 2. Куда тыкать в проекте (Карта файлов)

| Что просит показать препод | Файл | Что внутри |
|---|---|---|
| **Компоненты анимации и структуры `BlobAsset`** | [`Components/AnimationComponents.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Components/AnimationComponents.cs) | `AnimationKeyframe`, `AnimationClipBlob`, `AnimationClipSetBlob`, `AnimationClipsHolder`, `AnimationState`, `AnimationTransition`, `TransitionInfo` |
| **Запекание клипов в `BlobAsset` (Baker)** | [`Authoring/AnimationClipsAuthoring.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Authoring/AnimationClipsAuthoring.cs) | `BlobBuilder` → `AddBlobAsset`, добавляет `AnimationState`, `AnimationTransition` и `PostTransformMatrix` |
| **Утилита запуска плавного перехода** | [`Systems/AnimationUtilities.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/AnimationUtilities.cs) | `[BurstCompile]` метод `StartAnimationTransition` |
| **Параллельная Burst-система проигрывания и блендинга** | [`Systems/AnimationPlayerSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/AnimationPlayerSystem.cs) | `AnimationPlayerJob : IJobEntity` (`ScheduleParallel`), `SampleClip`, `lerp / slerp / smoothstep`, запись в `PostTransformMatrix` |
| **Где запускаются переходы между клипами** | [`Systems/SlimeMovementSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/SlimeMovementSystem.cs) и [`Systems/SlimeAttackSystem.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Scripts/Systems/SlimeAttackSystem.cs) | При `Move → Attack` переход в клип `1` (`Attack_Lunge`), при `Attack → Move` — обратно в клип `0` (`Walk_Hop`) за `0.35` сек |
| **Настройка самих 2 клипов на префабах** | [`Editor/SlimeSceneAutoSetup.cs`](file:///D:/Project_folders/Unity%20Projects/SlimeProject/Assets/Editor/SlimeSceneAutoSetup.cs) | Клип 0 `Walk_Hop` (прыжок со сжатием/растяжением) и клип 1 `Attack_Lunge` (замах и выпад вперёд) |

---

## 3. Подробный разбор кода: «Препод ткнул в строчку — что отвечать»

### Файл 1: `AnimationComponents.cs` и `AnimationClipsAuthoring.cs`
* **`public BlobAssetReference<AnimationClipSetBlob> ClipsReference;`**  
  Ссылка на неизменяемый блок памяти в неуправляемой куче (`Allocator.Persistent`), где лежат все клипы и их ключевые кадры. Общая для всех слизней данного префаба.
* **`AddBlobAsset(ref blobRef, out _);`**  
  Регистрируем `BlobAsset` в системе запекания Unity, чтобы движок сам освободил память при выгрузке сцены (иначе будет утечка памяти).
* **`AddComponent(entity, new PostTransformMatrix { Value = float4x4.identity });`**  
  *Очень крутой момент, который точно оценят!*  
  Обычный `LocalTransform` в DOTS хранит позицию, поворот и **только один общий `float Scale`** (нельзя сплющить объект только по `Y`). А встроенный компонент **`PostTransformMatrix`** хранит полную матрицу `float4x4`, которая применяется в локальных координатах **поверх `LocalTransform`**:
  1. Можно делать **3D squash & stretch** (сплющивание и растягивание по разным осям), локальный прыжок вверх и выпад вперёд.
  2. Это **не ломает** игровые координаты `LocalTransform.Position`, поиск клетки Flow Field и физику!

### Файл 2: `AnimationUtilities.cs`
* **`if (transition.Active == 0 && info.TargetClipID == currentState.CurrentClipID) return;`**  
  Защита: если нужный клип уже и так играет, переход не запускаем.
* **`if (transition.Active == 1 && info.TargetClipID == transition.TargetClipID) return;`**  
  Защита: если мы уже прямо сейчас переходим в этот же клип, не сбрасываем переход заново.
* **`transition.Active = 1; transition.NeedsStart = 1;`**  
  Два флага перехода: `NeedsStart` сработает ровно 1 раз в начале перехода, а `Active` будет равен `1` до тех пор, пока `Elapsed < Duration`.

### Файл 3: `AnimationPlayerSystem.cs` (`AnimationPlayerJob : IJobEntity`)
* **`[BurstCompile]` и `state.Dependency = job.ScheduleParallel(state.Dependency);`**  
  Подтверждение главного требования ТЗ: вся анимация выполняется в **Burst** и распараллелена на все ядра процессора через **`IJobEntity`**.
* **`if (transition.Active == 0)`**  
  Ветка обычного проигрывания одного клипа: двигаем `animState.Time += DeltaTime * animState.Speed`, берём позу из `SampleClip` и записываем матрицу **`float4x4.TRS(pos, rot, scale)`** в `postTransform.Value`.
* **Ветка плавного перехода (`transition.Active == 1`):**
  1. Продвигаем время **обоих клипов** (`animState.Time` и `transition.TargetTime`), чтобы новая анимация уже двигалась во время перехода, а не застывала.
  2. Берём позу `A` из текущего клипа и позу `B` из целевого клипа через `SampleClip`.
  3. Считаем вес смешивания `blend`:
     ```csharp
     float rawT = math.saturate(transition.Elapsed / math.max(0.001f, transition.Duration));
     float blend = math.smoothstep(0f, 1f, rawT);
     ```
     *Зачем `smoothstep`?* Обычный линейный `rawT` даёт чуть резковатый старт/стоп, а `smoothstep` делает плавную S-кривую от `0` до `1`.
  4. Смешиваем позы:
     * `math.lerp(posA, posB, blend)` — линейная интерполяция смещения,
     * **`math.slerp(rotA, rotB, blend)`** — **сферическая** интерполяция кватернионов поворота (повороты нельзя смешивать обычным `lerp`),
     * `math.lerp(scaleA, scaleB, blend)` — плавное смешивание 3D-масштаба.
  5. Когда `transition.Elapsed >= transition.Duration`: делаем `CurrentClipID = targetIdx`, `Time = TargetTime`, выключаем `Active = 0`.
* **Внутри `SampleClip`:**
  * `math.fmod(time, duration)` — зацикливает время клипа (как остаток от деления `%`, только для `float`).
  * Ищет два соседних ключевых кадра вокруг `tClip` и интерполирует между ними через `lerp` и `slerp`.

### Файл 4: Интеграция с другими системами
* В **`WaveSpawnerSystem.cs`** каждому слизню при спавне даётся случайное стартовое `AnimationState.Time = rng.NextFloat(0f, 0.6f)`, чтобы рой прыгал естественно вразнобой, а красные быстрые слизни имеют `Speed = 1.3f`.
* В **`SlimeMovementSystem.cs`** при переходе `Move → Attack` вызывается `AnimationUtilities.StartAnimationTransition` в клип `1` (`Attack_Lunge`, `0.35` сек).
* В **`SlimeAttackSystem.cs`** при переходе `Attack → Move` (если увести башню WASD) вызывается `AnimationUtilities.StartAnimationTransition` обратно в клип `0` (`Walk_Hop`, `0.35` сек).

---

## 4. Что ещё починили при проверке прошлых практик
* **Практика №2 (`DynamicBuffer<DamageBufferElement>`):** раньше буфер урона на башне был, но в него никто не писал. Теперь в него пишут и **`PhysicsEventsSystem`** (при физическом ударе), и **`SlimeAttackSystem`** (во время атаки через `Ecb.AppendToBuffer`), а **`TowerDamageBufferSystem`** списывает накопленный урон — теперь HP башни реально падает в HUD!
* **Баланс для защиты:** интервалы волн выставлены на `0 / 8 / 10` сек и урон башни `12 DPS`, чтобы битва шла спокойно и можно было долго показывать преподу и прыжки, и выпады, и плавные переходы при движении башни WASD.

---

## 5. Как красиво показать 7-ю практику на защите
1. Запусти **Play Mode**: сразу видно, как слизни **прыгают со сжатием и растяжением** (`Walk_Hop`), огибая 4 стены.
2. Когда слизни доходят до башни, они **плавно за 0.35 сек переходят** в клип **атаки с замахом и выпадом вперёд** (`Attack_Lunge`), и здоровье башни в HUD начинает снижаться.
3. Понажимай **WASD** — башня отъезжает, слизни **плавно переходят обратно** в клип прыжков (`Walk_Hop`) и гонятся за башней.
4. Открой `AnimationPlayerSystem.cs` и покажи `[BurstCompile]`, `IJobEntity`, `ScheduleParallel`, `BlobAssetReference` и `PostTransformMatrix` — ноль Managed-компонентов и `Animator`.
