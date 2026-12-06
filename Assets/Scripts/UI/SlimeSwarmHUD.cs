using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace SlimeSwarm
{
    // Пользовательский интерфейс MonoBehaviour на базе Canvas с автомасштабированием под любое разрешение (16:9, 21:9 и т.д.)
    public class SlimeSwarmHUD : MonoBehaviour
    {
        private float _currentFps = 60f;
        private float _uiUpdateTimer = 0f;
        private int _cachedSlimeCount = 0;
        private float _cachedTowerHp = 10000f;
        private float _cachedTowerMaxHp = 10000f;
        private int _currentWave = 0;
        private bool _allWavesSpawned = false;

        // Данные о ближайшем слизне, рассчитанные в ECS
        private bool _hasNearestSlime = false;
        private float _nearestDistance = 0f;
        private float _nearestHp = 0f;

        // Последнее событие из мира Entity
        private string _lastEventMessage = "Ожидание волн...";

        private EntityQuery _slimeQuery;
        private EntityQuery _moveStateQuery;
        private EntityQuery _attackStateQuery;
        private EntityQuery _towerQuery;
        private EntityQuery _wavesQuery;
        private EntityQuery _nearestQuery;
        private bool _queriesInitialized = false;

        private int _movingCount = 0;
        private int _attackingCount = 0;

        // Элементы UI
        private Text _fpsText;
        private Text _waveText;
        private Text _countText;
        private Text _statesText;
        private Text _towerText;
        private Text _nearestText;
        private Text _eventText;

        private void Awake()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
        }

        private void OnEnable()
        {
            // подписываемся на C#-событие из WaveNotificationSystem
            GameEvents.OnWaveCompleted += HandleWaveCompleted;
        }

        private void OnDisable()
        {
            // обязательно отписываемся, чтобы не было утечки памяти
            GameEvents.OnWaveCompleted -= HandleWaveCompleted;
        }

        private void HandleWaveCompleted(int waveNumber)
        {
            _lastEventMessage = $"Событие: Волна {waveNumber} начата!";
            if (_eventText != null)
            {
                _eventText.text = _lastEventMessage;
            }
        }

        private void Start()
        {
            BuildCanvasUI();
            InitQueries();
            UpdateCachedData();
            RefreshLabels();
        }

        private void BuildCanvasUI()
        {
            // Создаем EventSystem для работы кнопки, если его еще нет на сцене
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                esGo.AddComponent<InputSystemUIInputModule>();
#else
                esGo.AddComponent<StandaloneInputModule>();
#endif
            }

            // Canvas в режиме ConstantPixelSize + pixelPerfect дает идеально четкий шрифт 1:1 без мыла
            GameObject canvasGo = new GameObject("SlimeSwarmHUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = Screen.height >= 1400 ? 1.5f : 1f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Фон панели, закрепленный в левом верхнем углу
            GameObject panelGo = new GameObject("HudPanel");
            panelGo.transform.SetParent(canvasGo.transform, false);

            Image panelImg = panelGo.AddComponent<Image>();
            panelImg.color = new Color(0.08f, 0.1f, 0.14f, 0.88f);

            RectTransform panelRect = panelGo.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = new Vector2(12f, -12f);
            panelRect.sizeDelta = new Vector2(345f, 272f);

            VerticalLayoutGroup layout = panelGo.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 10, 10);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            CreateLabel(panelGo.transform, font, "Арена Слизней — DOTS", 15, FontStyle.Bold, Color.white, 22f, TextAnchor.MiddleCenter);
            _fpsText = CreateLabel(panelGo.transform, font, "FPS: 60.0", 14, FontStyle.Bold, Color.green, 20f, TextAnchor.MiddleLeft);
            _waveText = CreateLabel(panelGo.transform, font, "Волна: 1", 14, FontStyle.Bold, Color.white, 20f, TextAnchor.MiddleLeft);
            _countText = CreateLabel(panelGo.transform, font, "Количество в рое: 0", 14, FontStyle.Bold, Color.white, 20f, TextAnchor.MiddleLeft);
            _statesText = CreateLabel(panelGo.transform, font, "Состояния: Движ. 0 | Атака 0", 13, FontStyle.Bold, new Color(1f, 0.88f, 0.4f), 20f, TextAnchor.MiddleLeft);
            _towerText = CreateLabel(panelGo.transform, font, "Башня: 10000 / 10000 (100%)", 14, FontStyle.Bold, Color.white, 20f, TextAnchor.MiddleLeft);
            _nearestText = CreateLabel(panelGo.transform, font, "Ближайший слизень: не обнаружен", 13, FontStyle.Bold, Color.white, 20f, TextAnchor.MiddleLeft);
            _eventText = CreateLabel(panelGo.transform, font, _lastEventMessage, 13, FontStyle.Bold, Color.cyan, 20f, TextAnchor.MiddleLeft);
            CreateLabel(panelGo.transform, font, "Управление: WASD / стрелки (башня)", 12, FontStyle.Italic, new Color(0.8f, 0.85f, 0.9f), 18f, TextAnchor.MiddleLeft);

            // Кнопка очистки слизней
            CreateButton(panelGo.transform, font, "Уничтожить всех слизней", ClearAllSlimes);
        }

        private Text CreateLabel(Transform parent, Font font, string text, int fontSize, FontStyle style, Color color, float height, TextAnchor alignment)
        {
            GameObject go = new GameObject("Label");
            go.transform.SetParent(parent, false);

            RectTransform rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0f, height);

            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = text;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;

            return txt;
        }

        private void CreateButton(Transform parent, Font font, string label, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnGo = new GameObject("ClearButton");
            btnGo.transform.SetParent(parent, false);

            RectTransform rect = btnGo.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0f, 32f);

            Image img = btnGo.AddComponent<Image>();
            img.color = new Color(0.22f, 0.32f, 0.48f, 1f);

            Button btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            GameObject txtGo = new GameObject("Text");
            txtGo.transform.SetParent(btnGo.transform, false);
            RectTransform txtRect = txtGo.AddComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;

            Text txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.text = label;
            txt.fontSize = 14;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
        }

        private void InitQueries()
        {
            var defaultWorld = World.DefaultGameObjectInjectionWorld;
            if (defaultWorld != null && defaultWorld.IsCreated)
            {
                var em = defaultWorld.EntityManager;
                _slimeQuery = em.CreateEntityQuery(typeof(SlimeTag));
                _moveStateQuery = em.CreateEntityQuery(typeof(SlimeTag), typeof(SlimeMoveState));
                _attackStateQuery = em.CreateEntityQuery(typeof(SlimeTag), typeof(SlimeAttackState));
                _towerQuery = em.CreateEntityQuery(typeof(TargetTowerTag), typeof(TowerComponent));
                _wavesQuery = em.CreateEntityQuery(typeof(WavesHolder));
                _nearestQuery = em.CreateEntityQuery(typeof(NearestSlimeInfo));
                _queriesInitialized = true;
            }
        }

        private void Update()
        {
            if (Time.frameCount > 3 && Time.unscaledDeltaTime > 0.0001f)
            {
                float instantFps = 1.0f / Time.unscaledDeltaTime;
                _currentFps = Mathf.Lerp(_currentFps, instantFps, Time.unscaledDeltaTime * 6f);
            }

            _uiUpdateTimer += Time.unscaledDeltaTime;
            if (_uiUpdateTimer >= 0.15f)
            {
                _uiUpdateTimer = 0f;
                UpdateCachedData();
                RefreshLabels();
            }
        }

        private void UpdateCachedData()
        {
            if (!_queriesInitialized)
            {
                InitQueries();
                if (!_queriesInitialized) return;
            }

            // CalculateEntityCount учитывает только сущности с включенным IEnableableComponent
            _cachedSlimeCount = _slimeQuery.CalculateEntityCount();
            _movingCount = _moveStateQuery.CalculateEntityCount();
            _attackingCount = _attackStateQuery.CalculateEntityCount();

            if (_towerQuery.CalculateEntityCount() > 0)
            {
                // using автоматически освободит временный NativeArray (Allocator.Temp)
                using var towers = _towerQuery.ToComponentDataArray<TowerComponent>(Allocator.Temp);
                if (towers.Length > 0)
                {
                    _cachedTowerHp = towers[0].Health;
                    _cachedTowerMaxHp = towers[0].MaxHealth;
                }
            }

            if (_wavesQuery.CalculateEntityCount() > 0)
            {
                using var waves = _wavesQuery.ToComponentDataArray<WavesHolder>(Allocator.Temp);
                if (waves.Length > 0)
                {
                    _currentWave = waves[0].CurrentWaveIndex;
                    _allWavesSpawned = waves[0].AllWavesSpawned;
                }
            }

            if (_nearestQuery.CalculateEntityCount() > 0)
            {
                using var nearestData = _nearestQuery.ToComponentDataArray<NearestSlimeInfo>(Allocator.Temp);
                if (nearestData.Length > 0)
                {
                    _hasNearestSlime = nearestData[0].HasTarget;
                    _nearestDistance = nearestData[0].Distance;
                    _nearestHp = nearestData[0].Health;
                }
            }
        }

        private void RefreshLabels()
        {
            if (_fpsText == null) return;

            _fpsText.text = $"FPS: {_currentFps:F1}";
            _fpsText.color = _currentFps >= 50f ? Color.green : (_currentFps >= 30f ? Color.yellow : Color.red);

            _waveText.text = _allWavesSpawned ? "Все волны вышли!" : $"Волна: {_currentWave + 1}";
            _countText.text = $"Количество в рое: {_cachedSlimeCount:N0}";
            _statesText.text = $"Состояния: Движ. {_movingCount:N0} | Атака {_attackingCount:N0}";

            float hpPct = _cachedTowerMaxHp > 0f ? (_cachedTowerHp / _cachedTowerMaxHp) * 100f : 0f;
            _towerText.text = $"Башня: {_cachedTowerHp:F0} / {_cachedTowerMaxHp:F0} ({hpPct:F0}%)";

            _nearestText.text = _hasNearestSlime
                ? $"Ближайший слизень: {_nearestDistance:F1} м (HP: {_nearestHp:F0})"
                : "Ближайший слизень: не обнаружен";

            _eventText.text = _lastEventMessage;
        }

        private void ClearAllSlimes()
        {
            if (!_queriesInitialized) InitQueries();
            if (!_queriesInitialized) return;

            var defaultWorld = World.DefaultGameObjectInjectionWorld;
            var em = defaultWorld.EntityManager;
            em.DestroyEntity(_slimeQuery);
        }
    }
}
