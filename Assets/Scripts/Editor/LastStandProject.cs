using System;
using System.Collections.Generic;
using System.IO;
using LastStand;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LastStandEditor
{
    public static partial class LastStandProject
    {
        const string Warehouse = "Assets/Scenes/Level_01_Warehouse.unity";
        const string Outpost = "Assets/Scenes/Level_02_MilitaryOutpost.unity";
        const string Output = "Builds/Windows/Last Stand.exe";
        static readonly Dictionary<string, Material> palette = new();

        [MenuItem("Last Stand/Create Game Scenes", priority = 0)]
        public static void CreateScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            palette.Clear();
            BuildPalette();
            var zombie = CreateZombie();
            var clips = CreateAudio();
            Assemble(Warehouse, false, zombie, clips);
            Assemble(Outpost, true, zombie, clips);
            PlayerSettings.productName = "Last Stand - Zombie Survival";
            PlayerSettings.companyName = "Last Stand";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.runInBackground = true;
            var scenes = new List<EditorBuildSettingsScene>
            {
                new(Warehouse, true),
                new(Outpost, true)
            };
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.path != Warehouse && scene.path != Outpost) scenes.Add(scene);
            }

            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(Warehouse);
            Debug.Log("Last Stand: both authored scenes and navigation assets are ready.");
        }

        [MenuItem("Last Stand/Build Windows Player", priority = 1)]
        public static void BuildWindows()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { Warehouse, Outpost },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport result = BuildPipeline.BuildPlayer(options);
            if (result.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Windows build failed: {result.summary.result} ({result.summary.totalErrors} errors)");
            Debug.Log($"Windows build verified: {Output} ({result.summary.totalSize:N0} bytes)");
        }

        static void Assemble(string path, bool outpost, ZombieAgent prefab, AudioClip[] clips)
        {
            Scene scene = EditorSceneManager.OpenScene(path);
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.GetComponent<Mission>() != null) return;

            var camera = Camera.main;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Shade(outpost ? "#748384" : "#253B43");
            camera.fieldOfView = 64;
            camera.nearClipPlane = .065f;
            camera.farClipPlane = 180;
            Light sun = Object.FindFirstObjectByType<Light>();
            sun.color = Shade(outpost ? "#FFD29B" : "#E5F3FF");
            sun.intensity = outpost ? 1.35f : .85f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(outpost ? 28 : 64, -47, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Shade(outpost ? "#9EA9A6" : "#8CA6B5");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = camera.backgroundColor;
            RenderSettings.fogDensity = outpost ? .011f : .008f;
            RenderSettings.skybox = null;
            DynamicGI.UpdateEnvironment();

            var geometry = new GameObject(outpost ? "Outpost Geometry" : "Warehouse Geometry");
            var art = new GameObject("Set Dressing").transform;
            BuildArena(geometry.transform, art, outpost);
            var extraction = Node("Extraction", null, new Vector3(0, 0, outpost ? 29 : 23));
            CreateExtraction(geometry.transform, art, extraction, out var locked, out var ready);
            var cache = Node("Ammo Cache", null, new Vector3(outpost ? 7 : -7, 0, outpost ? -12 : -13));
            Box("Supply box", geometry.transform, cache.position + Vector3.up * .36f, new Vector3(1.5f, .72f, .72f), "Metal");
            Box("Locker indicator", art, cache.position + new Vector3(0, .4f, -.38f), new Vector3(.9f, .1f, .025f), "Mint");
            Sign("AMMUNITION  /  E", art, cache.position + Vector3.up * 1.22f, .04f, "#9FF5D8");

            var locations = new GameObject("Infected Spawn Points").transform;
            Vector3[] positions = outpost
                ? new[] { new Vector3(0, 0, 18), new Vector3(14, 0, 24), new Vector3(-14, 0, 22), new Vector3(15, 0, 1), new Vector3(-15, 0, -2) }
                : new[] { new Vector3(0, 0, 10), new Vector3(-12, 0, 15), new Vector3(12, 0, 15), new Vector3(12, 0, 0), new Vector3(-12, 0, 1) };
            var spawnPoints = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
                spawnPoints[i] = Node($"Breach {i + 1:00}", locations, positions[i]);

            SurvivorController player = CreatePlayer(camera, outpost, clips);
            var controller = new GameObject("Mission");
            var waves = controller.AddComponent<WaveDirector>();
            waves.Configure(prefab, spawnPoints, outpost ? new[] { 3, 3, 4 } : new[] { 2, 3 },
                outpost ? 3.5f : 2.65f, 14);
            var mission = controller.AddComponent<Mission>();
            mission.Configure(outpost, player, waves, extraction, locked, ready, cache);
            WireCanvas(mission);

            var surface = geometry.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.layerMask = 1;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            if (surface.navMeshData == null)
                throw new InvalidOperationException($"Navigation bake failed for {path}");
            string navPath = Path.ChangeExtension(path, ".navmesh.asset");
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);
            foreach (Transform point in spawnPoints)
            {
                if (!NavMesh.SamplePosition(point.position, out _, .45f, NavMesh.AllAreas))
                    throw new InvalidOperationException($"Spawn point {point.name} is off the NavMesh in {path}");
            }

            if (!NavMesh.SamplePosition(extraction.position, out _, .45f, NavMesh.AllAreas))
                throw new InvalidOperationException($"Extraction is off the NavMesh in {path}");

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException($"Could not save {path}");
        }

        static SurvivorController CreatePlayer(Camera camera, bool outpost, AudioClip[] clips)
        {
            var root = new GameObject("Survivor");
            root.layer = 8;
            root.transform.position = new Vector3(0, .04f, outpost ? -24 : -18);
            var controller = root.AddComponent<CharacterController>();
            controller.center = Vector3.up * .92f;
            controller.radius = .32f;
            controller.height = 1.84f;
            controller.stepOffset = .21f;

            Transform body = Node("Model", root.transform, Vector3.zero);
            var pose = BuildCharacter(root, body, false);
            Transform weapon = Node("Field Rifle", body, new Vector3(.3f, 1.29f, .42f));
            Box("Receiver", weapon, new Vector3(0, 0, .12f), new Vector3(.15f, .16f, .48f), "Black", false);
            Box("Top rail", weapon, new Vector3(0, .101f, .1f), new Vector3(.109f, .047f, .33f), "Steel", false);
            Box("Rear stock", weapon, new Vector3(0, -.024f, -.2f), new Vector3(.12f, .11f, .29f), "Black", false);
            Box("Handguard", weapon, new Vector3(0, .005f, .4f), new Vector3(.16f, .13f, .31f), "Metal", false);
            Box("Barrel", weapon, new Vector3(0, .035f, .61f), new Vector3(.065f, .065f, .27f), "Black", false);
            Box("Magazine", weapon, new Vector3(0, -.157f, .18f), new Vector3(.095f, .24f, .14f), "Black", false);
            Box("Painted ID", weapon, new Vector3(.078f, .015f, .09f), new Vector3(.012f, .055f, .17f), "Amber", false);
            Transform muzzle = Node("Muzzle", weapon, new Vector3(0, .035f, .743f));

            var tracer = Node("Tracer", root.transform, Vector3.zero).gameObject.AddComponent<LineRenderer>();
            tracer.sharedMaterial = palette["Tracer"];
            tracer.widthMultiplier = .032f;
            tracer.positionCount = 2;
            tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tracer.enabled = false;
            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0;

            var rifle = root.AddComponent<FieldRifle>();
            rifle.Configure(camera, muzzle, tracer, audio, clips[0], clips[1], clips[2], clips[3]);
            var player = root.AddComponent<SurvivorController>();
            player.Configure(camera, rifle, pose);
            camera.transform.SetPositionAndRotation(root.transform.position + new Vector3(.8f, 2.25f, -3.15f), Quaternion.Euler(8,0,0));
            return player;
        }

        static ZombieAgent CreateZombie()
        {
            const string file = "Assets/Prefabs/Infected.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<ZombieAgent>(file);
            if (existing != null) return existing;

            var root = new GameObject("Infected");
            root.layer = 9;
            var solid = root.AddComponent<CapsuleCollider>();
            solid.height = 1.89f;
            solid.center = Vector3.up * .945f;
            solid.radius = .35f;
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = .38f;
            agent.height = 1.88f;
            agent.acceleration = 15;
            agent.angularSpeed = 620;
            Transform body = Node("Model", root.transform, Vector3.zero);
            var pose = BuildCharacter(root, body, true);
            GameObject glow = Box("Impact flash", body, new Vector3(0, 1.26f, .19f), new Vector3(.43f, .21f, .08f), "Amber", false);
            glow.SetActive(false);
            root.AddComponent<ZombieAgent>().Configure(pose, glow);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, file).GetComponent<ZombieAgent>();
            Object.DestroyImmediate(root);
            return saved;
        }

        static CharacterPose BuildCharacter(GameObject root, Transform body, bool infected)
        {
            string uniform = infected ? "Rag" : "Jacket";
            string legs = infected ? "Torn" : "Black";
            string skin = infected ? "Skin" : "Glove";
            Box("Hips", body, new Vector3(0, .84f, 0), new Vector3(.46f, .22f, .31f), legs, false);
            Box("Torso", body, new Vector3(0, 1.195f, 0), new Vector3(.56f, .56f, .36f), uniform, false);
            Box("Neck", body, new Vector3(0, 1.5f, 0), new Vector3(.15f, .16f, .15f), skin, false);
            Box("Head", body, new Vector3(0, 1.69f, .025f), new Vector3(.33f, .35f, .32f), skin, false);
            if (infected)
            {
                Box("Jaw", body, new Vector3(.02f, 1.52f, .118f), new Vector3(.245f, .112f, .24f), "Torn", false);
                for (int i = 0; i < 3; i++)
                    Box("Rib", body, new Vector3(-.03f, 1.04f + .09f * i, .188f), new Vector3(.21f, .031f, .03f), "Skin", false);
                Box("Left eye", body, new Vector3(-.085f, 1.73f, .188f), new Vector3(.065f, .044f, .026f), "Amber", false);
                Box("Right eye", body, new Vector3(.085f, 1.73f, .188f), new Vector3(.065f, .044f, .026f), "Amber", false);
            }
            else
            {
                Box("Helmet", body, new Vector3(0, 1.79f, .018f), new Vector3(.412f, .24f, .39f), "Metal", false);
                Box("Visor", body, new Vector3(0, 1.703f, .196f), new Vector3(.34f, .099f, .044f), "Mint", false);
                Box("Backpack", body, new Vector3(0, 1.233f, -.249f), new Vector3(.42f, .51f, .215f), "Black", false);
                Box("Pack patch", body, new Vector3(0, 1.30f, -.362f), new Vector3(.24f, .079f, .02f), "Amber", false);
                Box("Tank", body, new Vector3(-.138f, 1.07f, -.39f), new Vector3(.095f, .29f, .085f), "Metal", false);
            }

            var armPivots = new Transform[2];
            var legPivots = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                Transform arm = Node("Shoulder", body, new Vector3(side * .356f, 1.41f, .01f));
                Box("Sleeve", arm, new Vector3(0, -.19f, 0), new Vector3(.184f, .38f, .195f), uniform, false);
                Box("Hand", arm, new Vector3(0, -.45f, .013f), new Vector3(.14f, .16f, .15f), skin, false);
                Transform leg = Node("Hip", body, new Vector3(side * .146f, .83f, 0));
                Box("Trouser", leg, new Vector3(0, -.355f, 0), new Vector3(.196f, .72f, .22f), legs, false);
                Box("Boot", leg, new Vector3(0, -.76f, .058f), new Vector3(.217f, .14f, .34f), "Black", false);
                if (!infected)
                    Box("Knee guard", leg, new Vector3(0, -.38f, .113f), new Vector3(.155f, .147f, .052f), "Metal", false);
                armPivots[i] = arm;
                legPivots[i] = leg;
            }

            var pose = root.AddComponent<CharacterPose>();
            pose.Configure(legPivots, armPivots, body, infected);
            return pose;
        }

        static Transform Node(string name, Transform parent, Vector3 position)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, string material, bool solid = true)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = palette[material];
            if (!solid) Object.DestroyImmediate(box.GetComponent<Collider>());
            else box.isStatic = true;
            return box;
        }

        static void Sign(string value, Transform parent, Vector3 position, float size, string color)
        {
            Transform t = Node(value, parent, position);
            TextMesh sign = t.gameObject.AddComponent<TextMesh>();
            sign.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            sign.GetComponent<MeshRenderer>().sharedMaterial = sign.font.material;
            sign.text = value;
            sign.fontSize = 64;
            sign.characterSize = size;
            sign.anchor = TextAnchor.MiddleCenter;
            sign.alignment = TextAlignment.Center;
            sign.color = Shade(color);
        }

        static Color Shade(string value)
        {
            ColorUtility.TryParseHtmlString(value, out var result);
            return result;
        }

        static void BuildPalette()
        {
            Paint("Asphalt", "#283A41", .04f);
            Paint("Concrete", "#526165", .18f);
            Paint("Steel", "#607786", .33f);
            Paint("Metal", "#2C4B55", .31f);
            Paint("Black", "#17252D", .12f);
            Paint("Cargo", "#BA6537", .22f);
            Paint("Cargo Dark", "#634031", .22f);
            Paint("Sand", "#94826E", .05f);
            Paint("Sand Dark", "#665C53", .05f);
            Paint("Olive", "#6E7961", .16f);
            Paint("Olive Dark", "#3D554D", .16f);
            Paint("Jacket", "#BB894C", .15f);
            Paint("Glove", "#77705C", .08f);
            Paint("Skin", "#A5AE69", .09f);
            Paint("Rag", "#6F6266", .04f);
            Paint("Torn", "#686C5D", .07f);
            Paint("Amber", "#FFC16C", .23f, true);
            Paint("Mint", "#73EFD8", .21f, true);
            Paint("Red", "#FA664E", .20f, true);
            Paint("Tracer", "#FFC16C", 0, true, true);
        }

        static void Paint(string name, string color, float smoothness, bool glow = false, bool unlit = false)
        {
            string path = $"Assets/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
                material.SetColor("_BaseColor", Shade(color));
                if (!unlit) material.SetFloat("_Smoothness", smoothness);
                if (glow && !unlit)
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", Shade(color) * 1.4f);
                }

                AssetDatabase.CreateAsset(material, path);
            }
            palette[name] = material;
        }

        static AudioClip[] CreateAudio()
        {
            var clips = new AudioClip[4];
            string[] names = { "Rifle Pulse", "Magazine Slide", "Empty Click", "Impact" };
            float[] seconds = { .23f, .75f, .075f, .13f };
            const int rate = 22050;
            var random = new System.Random(731);
            for (int i = 0; i < clips.Length; i++)
            {
                string path = $"Assets/Audio/{names[i]}.wav";
                if (!File.Exists(path))
                {
                    int count = Mathf.RoundToInt(seconds[i] * rate);
                    using var stream = new BinaryWriter(File.Create(path));
                    stream.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                    stream.Write(36 + count * 2);
                    stream.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                    stream.Write(16);
                    stream.Write((short)1);
                    stream.Write((short)1);
                    stream.Write(rate);
                    stream.Write(rate * 2);
                    stream.Write((short)2);
                    stream.Write((short)16);
                    stream.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                    stream.Write(count * 2);
                    for (int sample = 0; sample < count; sample++)
                    {
                        float t = sample / (float)rate;
                        float noise = (float)random.NextDouble() * 2 - 1;
                        float wave = i switch
                        {
                            0 => Mathf.Exp(-t * 27) * (.68f * noise + .29f * Mathf.Sin(880 * t / (1 + 12 * t))),
                            1 => .36f * noise * (Pulse(t, .025f, 130) + Pulse(t, .26f, 65) + Pulse(t, .59f, 130)),
                            2 => Mathf.Exp(-t * 95) * (.50f * noise + .2f * Mathf.Sin(11400 * t)),
                            _ => Mathf.Exp(-t * 43) * (.34f * noise + .45f * Mathf.Sin(1830 * t / (1 + 17 * t)))
                        };
                        stream.Write((short)(Mathf.Clamp(wave, -1, 1) * 32767));
                    }
                }

                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                clips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            return clips;
        }

        static float Pulse(float time, float start, float decay) =>
            time < start ? 0 : Mathf.Exp(-(time - start) * decay);
    }
}
