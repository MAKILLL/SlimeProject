using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Unity.Scenes;

namespace SlimeSwarm.Editor
{
    public static class SlimeSceneAutoSetup
    {
        public const int TowerLayer = 6;
        public const int SlimeLayer = 7;
        public const int ObstacleLayer = 8;

        [MenuItem("Tools/Slime Swarm/Setup Scene", priority = 0)]
        public static void SetupCompleteScene()
        {
            EnsureLayer(TowerLayer, "Tower");
            EnsureLayer(SlimeLayer, "Slime");
            EnsureLayer(ObstacleLayer, "Obstacle");

            EnsureDirectory("Assets/Materials");
            EnsureDirectory("Assets/Prefabs");
            EnsureDirectory("Assets/Scenes");

            Material greenMat = CreateOrGetMaterial("Assets/Materials/GreenSlimeMaterial.mat", new Color(0.2f, 0.9f, 0.4f, 1f));
            Material redMat = CreateOrGetMaterial("Assets/Materials/RedSlimeMaterial.mat", new Color(0.95f, 0.25f, 0.25f, 1f));
            Material towerMat = CreateOrGetMaterial("Assets/Materials/TowerMaterial.mat", new Color(0.2f, 0.5f, 0.95f, 1f));
            Material floorMat = CreateOrGetMaterial("Assets/Materials/FloorMaterial.mat", new Color(0.18f, 0.2f, 0.25f, 1f));
            Material wallMat = CreateOrGetMaterial("Assets/Materials/WallMaterial.mat", new Color(0.55f, 0.58f, 0.65f, 1f));

            GameObject greenPrefab = CreateSlimePrefab("Assets/Prefabs/GreenSlimePrefab.prefab", greenMat, 100f, 5.0f);
            GameObject redPrefab = CreateSlimePrefab("Assets/Prefabs/RedSlimePrefab.prefab", redMat, 70f, 7.0f);

            string subScenePath = "Assets/Scenes/SlimeSubScene.unity";
            Scene subSceneAsset = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // конфиг Unity Physics
            GameObject physicsStepGo = new GameObject("PhysicsStep");
            var physicsStep = physicsStepGo.AddComponent<Unity.Physics.Authoring.PhysicsStepAuthoring>();
            physicsStep.SimulationType = Unity.Physics.SimulationType.UnityPhysics;
            physicsStep.Gravity = new Vector3(0, -9.81f, 0);
            physicsStep.SolverIterationCount = 1;
            physicsStep.MultiThreaded = true;

            // пол арены без коллайдера, чтобы не нагружать физику
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "ArenaPlane";
            plane.transform.position = Vector3.zero;
            plane.transform.localScale = new Vector3(12, 1, 12);
            MeshRenderer planeMr = plane.GetComponent<MeshRenderer>();
            planeMr.sharedMaterial = floorMat;
            planeMr.shadowCastingMode = ShadowCastingMode.Off;
            planeMr.receiveShadows = false;
            Collider planeCol = plane.GetComponent<Collider>();
            if (planeCol != null) Object.DestroyImmediate(planeCol);

            // башня: providesContacts = true нужен только на одном из сталкивающихся объектов
            GameObject tower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tower.name = "Tower";
            tower.layer = TowerLayer;
            tower.transform.position = new Vector3(0, 1.5f, 0);
            tower.transform.localScale = new Vector3(3f, 3f, 3f);
            MeshRenderer towerMr = tower.GetComponent<MeshRenderer>();
            towerMr.sharedMaterial = towerMat;
            towerMr.shadowCastingMode = ShadowCastingMode.Off;

            CapsuleCollider towerCol = tower.GetComponent<CapsuleCollider>();
            if (towerCol != null)
            {
                towerCol.providesContacts = true;
                towerCol.layerOverridePriority = 1;
                towerCol.excludeLayers = ~0;
                towerCol.includeLayers = 1 << SlimeLayer;
            }
            Rigidbody towerRb = tower.AddComponent<Rigidbody>();
            towerRb.isKinematic = true;

            var towerAuth = tower.AddComponent<TargetTowerAuthoring>();
            towerAuth.health = 10000f;
            towerAuth.attackRadius = 11f;
            towerAuth.damagePerSecond = 12f;

            // 4 стены вокруг центра для обхода по Flow Field
            CreateObstacleWall("Wall_North", new Vector3(0f, 1.5f, 22f), new Vector3(22f, 3f, 3f), wallMat);
            CreateObstacleWall("Wall_South", new Vector3(0f, 1.5f, -22f), new Vector3(22f, 3f, 3f), wallMat);
            CreateObstacleWall("Wall_East", new Vector3(22f, 1.5f, 0f), new Vector3(3f, 3f, 22f), wallMat);
            CreateObstacleWall("Wall_West", new Vector3(-22f, 1.5f, 0f), new Vector3(3f, 3f, 22f), wallMat);

            // синглтон префабов
            GameObject prefabHolderGo = new GameObject("PrefabHolder");
            var prefAuth = prefabHolderGo.AddComponent<PrefabHolderAuthoring>();
            prefAuth.greenSlimePrefab = greenPrefab;
            prefAuth.redSlimePrefab = redPrefab;

            // расписание волн (оптимальный объем для стабильного FPS)
            GameObject wavesGo = new GameObject("WavesManager");
            var wavesAuth = wavesGo.AddComponent<WavesAuthoring>();
            wavesAuth._waves = new List<EnemiesWave>
            {
                new EnemiesWave
                {
                    WaitTimeBeforeWave = 0f,
                    EnemiesInWave = new List<WaveEnemy>
                    {
                        new WaveEnemy { EnemyType = EnemyType.Green, Amount = 300 }
                    }
                },
                new EnemiesWave
                {
                    WaitTimeBeforeWave = 8f,
                    EnemiesInWave = new List<WaveEnemy>
                    {
                        new WaveEnemy { EnemyType = EnemyType.Green, Amount = 300 },
                        new WaveEnemy { EnemyType = EnemyType.Red, Amount = 200 }
                    }
                },
                new EnemiesWave
                {
                    WaitTimeBeforeWave = 10f,
                    EnemiesInWave = new List<WaveEnemy>
                    {
                        new WaveEnemy { EnemyType = EnemyType.Green, Amount = 400 },
                        new WaveEnemy { EnemyType = EnemyType.Red, Amount = 200 }
                    }
                }
            };

            EditorUtility.SetDirty(wavesGo);
            EditorUtility.SetDirty(prefabHolderGo);
            EditorSceneManager.SaveScene(subSceneAsset, subScenePath);

            // главная сцена с камерой, светом, HUD и вводом
            string mainScenePath = "Assets/Scenes/SlimeSwarmArena.unity";
            Scene mainScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera mainCam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<SlimeSwarmHUD>();
            camGo.AddComponent<PlayerInputController>();
            camGo.transform.position = new Vector3(0, 70, -65);
            camGo.transform.rotation = Quaternion.Euler(50, 0, 0);
            mainCam.backgroundColor = new Color(0.12f, 0.14f, 0.18f, 1f);
            mainCam.clearFlags = CameraClearFlags.SolidColor;

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(50, -30, 0);
            dirLight.intensity = 1.2f;

            GameObject subSceneHost = new GameObject("SlimeSubScene");
            var subSceneComp = subSceneHost.AddComponent<SubScene>();
            subSceneComp.SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(subScenePath);
            subSceneComp.AutoLoadScene = true;

            EditorSceneManager.SaveScene(mainScene, mainScenePath);
            EditorSceneManager.OpenScene(subScenePath, OpenSceneMode.Additive);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[SlimeSwarm] Сцена настроена.");
        }

        private static GameObject CreateSlimePrefab(string path, Material mat, float hp, float speed)
        {
            // куб вместо сферы: 12 треугольников вместо 760 для высокого FPS на слабых ПК
            GameObject slimeGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slimeGo.layer = SlimeLayer;
            slimeGo.transform.localScale = new Vector3(0.85f, 0.85f, 0.85f);

            MeshRenderer mr = slimeGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // слизни сталкиваются только с башней, между собой коллизии отключены
            BoxCollider col = slimeGo.GetComponent<BoxCollider>();
            if (col != null)
            {
                col.providesContacts = false;
                col.layerOverridePriority = 1;
                col.excludeLayers = ~0;
                col.includeLayers = 1 << TowerLayer;
            }

            Rigidbody rb = slimeGo.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.isKinematic = true;

            SlimeAuthoring slimeAuth = slimeGo.AddComponent<SlimeAuthoring>();
            slimeAuth.maxHealth = hp;
            slimeAuth.moveSpeed = speed;
            slimeAuth.attackRange = 3.5f;

            // добавляем 2 анимационных клипа (прыжки при ходьбе и выпад при атаке) для запекания в BlobAsset
            AnimationClipsAuthoring animAuth = slimeGo.AddComponent<AnimationClipsAuthoring>();
            animAuth.defaultSpeed = 1f;
            animAuth.clips = new List<ClipAuthoring>
            {
                new ClipAuthoring
                {
                    name = "Walk_Hop",
                    duration = 0.6f,
                    keyframes = new List<KeyframeAuthoring>
                    {
                        new KeyframeAuthoring { time = 0.00f, localOffset = new Vector3(0f, 0.00f, 0f), localEuler = new Vector3(0f, 0f, 0f), localScale = new Vector3(1.18f, 0.72f, 1.18f) },
                        new KeyframeAuthoring { time = 0.18f, localOffset = new Vector3(0f, 0.55f, 0f), localEuler = new Vector3(10f, 0f, 0f), localScale = new Vector3(0.82f, 1.32f, 0.82f) },
                        new KeyframeAuthoring { time = 0.38f, localOffset = new Vector3(0f, 0.75f, 0f), localEuler = new Vector3(4f, 0f, 0f), localScale = new Vector3(0.92f, 1.12f, 0.92f) },
                        new KeyframeAuthoring { time = 0.52f, localOffset = new Vector3(0f, 0.05f, 0f), localEuler = new Vector3(-6f, 0f, 0f), localScale = new Vector3(1.22f, 0.68f, 1.22f) }
                    }
                },
                new ClipAuthoring
                {
                    name = "Attack_Lunge",
                    duration = 0.55f,
                    keyframes = new List<KeyframeAuthoring>
                    {
                        new KeyframeAuthoring { time = 0.00f, localOffset = new Vector3(0f, 0.00f, -0.25f), localEuler = new Vector3(-22f, 0f, 0f), localScale = new Vector3(1.15f, 0.80f, 0.85f) },
                        new KeyframeAuthoring { time = 0.20f, localOffset = new Vector3(0f, 0.25f, 0.55f), localEuler = new Vector3(28f, 0f, 0f), localScale = new Vector3(0.80f, 0.90f, 1.45f) },
                        new KeyframeAuthoring { time = 0.38f, localOffset = new Vector3(0f, 0.05f, 0.15f), localEuler = new Vector3(8f, 0f, 0f), localScale = new Vector3(1.10f, 0.85f, 1.05f) },
                        new KeyframeAuthoring { time = 0.50f, localOffset = new Vector3(0f, 0.00f, -0.15f), localEuler = new Vector3(-12f, 0f, 0f), localScale = new Vector3(1.05f, 0.92f, 0.92f) }
                    }
                }
            };

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(slimeGo, path);
            GameObject.DestroyImmediate(slimeGo);
            return prefab;
        }

        private static void CreateObstacleWall(string name, Vector3 position, Vector3 scale, Material mat)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.layer = ObstacleLayer;
            wall.transform.position = position;
            wall.transform.localScale = scale;
            MeshRenderer mr = wall.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void EnsureLayer(int layerIndex, string layerName)
        {
            SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            if (layers != null && layerIndex < layers.arraySize)
            {
                SerializedProperty sp = layers.GetArrayElementAtIndex(layerIndex);
                if (string.IsNullOrEmpty(sp.stringValue))
                {
                    sp.stringValue = layerName;
                    tagManager.ApplyModifiedProperties();
                }
            }
        }

        private static void EnsureDirectory(string path)
        {
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
                AssetDatabase.Refresh();
            }
        }

        private static Material CreateOrGetMaterial(string path, Color color)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader uShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(uShader);
                mat.color = color;
                mat.SetFloat("_Smoothness", 0.5f);
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }
    }
}
