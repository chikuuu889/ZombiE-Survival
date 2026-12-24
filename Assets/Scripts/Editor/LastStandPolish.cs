using System;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastStandEditor
{
    public static partial class LastStandProject
    {
        const string PassRoot = "Environment Details";

        [MenuItem("Last Stand/Apply Scene Art Direction", priority = 5)]
        static void ApplyArtDirection()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            palette.Clear();
            BuildPalette();
            BuildEnvironmentMaterials();
            UpdateLevel(Warehouse, false);
            UpdateLevel(Outpost, true);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(Warehouse);
            Debug.Log("Warehouse and Outpost art direction saved. Both levels retain their baked navigation and mission setup.");
        }

        static void UpdateLevel(string path, bool outpost)
        {
            var scene = EditorSceneManager.OpenScene(path);
            var mission = UnityEngine.Object.FindFirstObjectByType<LastStand.Mission>();
            var geometry = UnityEngine.Object.FindFirstObjectByType<NavMeshSurface>();
            if (mission == null || geometry == null)
                throw new InvalidOperationException($"Missing the existing mission or navigation surface in {path}.");

            WireCanvas(mission);
            if (GameObject.Find(PassRoot) == null)
            {
                Transform dressing = Node(PassRoot, null, Vector3.zero);
                Transform physical = Node("Service structures", geometry.transform, Vector3.zero);
                ApplyLighting(mission.Player.View, outpost);
                ReviseOriginalSurfaces(geometry.transform, outpost);
                AddAmbience(dressing, outpost);
                if (outpost) DressOutpost(dressing, physical);
                else
                {
                    DressWarehouse(dressing, physical);
                    Transform titleCamera = Node("Title Camera Framing", dressing, new Vector3(-4.8f, 1.8f, -22.7f));
                    titleCamera.LookAt(new Vector3(-.8f, 1.5f, -11));
                    mission.SetTitleCamera(titleCamera);
                }
                RefreshNavigation(geometry);
            }
            MatchNavigationAssetName(geometry);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Could not save {path}.");
        }

        static void RefreshNavigation(NavMeshSurface surface)
        {
            var saved = surface.navMeshData;
            if (saved == null) throw new InvalidOperationException("The existing NavMesh asset is missing.");
            surface.BuildNavMesh();
            var rebaked = surface.navMeshData;
            if (rebaked == null || rebaked == saved) return;
            surface.RemoveData();
            EditorUtility.CopySerialized(rebaked, saved);
            surface.navMeshData = saved;
            surface.AddData();
            EditorUtility.SetDirty(saved);
            UnityEngine.Object.DestroyImmediate(rebaked);
        }

        static void MatchNavigationAssetName(NavMeshSurface surface)
        {
            var data = surface.navMeshData;
            string assetName = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(data));
            if (data.name == assetName) return;
            data.name = assetName;
            EditorUtility.SetDirty(data);
        }

        static void ReviseOriginalSurfaces(Transform geometry, bool outpost)
        {
            Swap(geometry.Find("Walkable floor"), outpost ? "Dry Ground" : "Worn Concrete");
            foreach (Transform item in geometry)
            {
                if (item.name.Contains("perimeter"))
                    Swap(item, outpost ? "Blast Wall" : "Old Plaster");
            }

            Transform art = GameObject.Find("Set Dressing").transform;
            foreach (Transform item in art)
            {
                switch (item.name)
                {
                    case "Frosted clerestory": Swap(item, "Clerestory"); break;
                    case "Pendant LED": Swap(item, "Tube Light"); break;
                    case "Wall panel": Swap(item, outpost ? "Blast Wall" : "Old Plaster"); break;
                    case "Base terrain": if (outpost) Swap(item, "Far Ground"); break;
                    case "Route paint": Swap(item, "Worn White"); break;
                    case "Practical light":
                        var lamp = item.GetComponent<Light>();
                        if (lamp != null) { lamp.color = Shade("#E8CAB1"); lamp.intensity *= .64f; }
                        break;
                }
                if (item.TryGetComponent<TextMesh>(out var sign))
                {
                    if (item.name.Contains("W A R E")) sign.text = "RIVERSIDE FREIGHT";
                    if (item.name.Contains("R E L A Y")) sign.text = "RELAY STATION";
                    if (item.name.Contains("E X T R A C T")) sign.text = "EVACUATION";
                    sign.color = Shade("#D3CAB5");
                }
            }
        }

        static void Swap(Transform item, string material)
        {
            if (item != null && item.TryGetComponent<Renderer>(out var renderer))
                renderer.sharedMaterial = palette[material];
        }

        static void ApplyLighting(Camera camera, bool outpost)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Shade(outpost ? "#92918D" : "#9C9B93");
            RenderSettings.fogColor = Shade(outpost ? "#928982" : "#504C46");
            RenderSettings.fogDensity = outpost ? .014f : .010f;
            var sun = UnityEngine.Object.FindFirstObjectByType<Light>();
            sun.color = Shade(outpost ? "#FFC79A" : "#F6E0C1");
            sun.intensity = outpost ? 1.6f : .8f;
            sun.transform.rotation = Quaternion.Euler(outpost ? 16 : 64, outpost ? -116 : -47, 0);
            if (outpost)
            {
                camera.clearFlags = CameraClearFlags.Skybox;
                const string skyPath = "Assets/Materials/Relay Sky.mat";
                var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
                if (sky == null)
                {
                    sky = new Material(Shader.Find("Skybox/Procedural"));
                    sky.SetColor("_SkyTint", Shade("#A4A6A2"));
                    sky.SetColor("_GroundColor", Shade("#A29383"));
                    sky.SetFloat("_AtmosphereThickness", 1.45f);
                    sky.SetFloat("_Exposure", .62f);
                    sky.SetFloat("_SunSize", .035f);
                    AssetDatabase.CreateAsset(sky, skyPath);
                }
                RenderSettings.skybox = sky;
                RenderSettings.sun = sun;
            }
            else
            {
                camera.backgroundColor = Shade("#413B34");
            }

            string path = $"Assets/Settings/{(outpost ? "Outpost" : "Warehouse")} Color.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                var tone = profile.Add<Tonemapping>(true);
                tone.mode.value = TonemappingMode.Neutral;
                var bloom = profile.Add<Bloom>(true);
                bloom.threshold.value = 1.15f;
                bloom.intensity.value = .16f;
                var vignette = profile.Add<Vignette>(true);
                vignette.intensity.value = .19f;
                var color = profile.Add<ColorAdjustments>(true);
                color.contrast.value = outpost ? 11 : 9;
                color.saturation.value = outpost ? -12 : -8;
                color.postExposure.value = outpost ? .05f : .2f;
                AssetDatabase.CreateAsset(profile, path);
                foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            }

            var volume = UnityEngine.Object.FindFirstObjectByType<Volume>();
            if (volume != null) volume.sharedProfile = profile;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        static void BuildEnvironmentMaterials()
        {
            Surface("Worn Concrete", "#73726A", 9, .27f, 82);
            Surface("Dry Ground", "#99836A", 12, .06f, 113);
            Surface("Far Ground", "#7F6C54", 21, .06f, 113);
            Surface("Old Plaster", "#67675F", 5, .23f, 92);
            Surface("Blast Wall", "#746B5B", 5, .18f, 72);
            Surface("Rusted Steel", "#5B4940", 2, .28f, 94);
            Surface("Wood", "#7D6550", 2, .16f, 13);
            Surface("Rubber", "#342F2A", 2, .21f, 54);
            Paint("Worn White", "#939085", .16f);
            Paint("Paper", "#C7BEA6", .18f);
            Paint("Safety Paint", "#BC8F49", .28f);
            Paint("Clerestory", "#9BABA8", .34f, true);
            Paint("Tube Light", "#E4D3B4", .25f, true);
            Paint("Lamp Lens", "#FFBF71", .22f, true);
            Paint("Hazard Brown", "#3E3730", .1f);
            Paint("Slate Glass", "#425157", .64f);
        }

        static void Surface(string name, string tint, int tile, float smoothness, int seed)
        {
            const string textureDirectory = "Assets/Materials/Surfaces";
            if (!AssetDatabase.IsValidFolder(textureDirectory))
                AssetDatabase.CreateFolder("Assets/Materials", "Surfaces");
            string texturePath = $"{textureDirectory}/{name}.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (tex == null)
            {
                const int size = 256;
                tex = new Texture2D(size, size, TextureFormat.RGB24, true)
                {
                    name = name,
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 8
                };
                var pixels = new Color32[size * size];
                var rng = new System.Random(seed);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = 2 * Mathf.PI * x / size, v = 2 * Mathf.PI * y / size;
                    float mottling = Mathf.Sin(u * 2 + Mathf.Cos(v * 3)) * Mathf.Cos(v * 2 - u) * .08f;
                    float grain = (float)rng.NextDouble() * .125f - .0625f;
                    float chips = Mathf.Max(0, Mathf.Sin(u * 23 + Mathf.Cos(v * 8)) * Mathf.Cos(v * 32 + u) - .66f);
                    float light = .81f + mottling + grain - chips * .31f;
                    pixels[y * size + x] = new Color(light, light, light, 1);
                }
                tex.SetPixels32(pixels);
                tex.Apply(true, false);
                AssetDatabase.CreateAsset(tex, texturePath);
            }

            Paint(name, tint, smoothness);
            Material material = palette[name];
            material.SetTexture("_BaseMap", tex);
            material.SetTextureScale("_BaseMap", new Vector2(tile, tile));
            EditorUtility.SetDirty(material);
        }

        static void DressWarehouse(Transform art, Transform physical)
        {
            Box("Loading bay backing", physical, new Vector3(9, 2.9f, 25.15f), new Vector3(7.2f, 5.8f, .45f), "Rusted Steel");
            Shutter(art, new Vector3(9, .05f, 24.84f), 6.7f);
            Sign("BAY 3", art, new Vector3(9, 5.7f, 24.59f), .065f, "#D9CEB6");
            Cabinet(physical, art, new Vector3(-15.75f, 0, -14.2f), "MAINS");
            Cabinet(physical, art, new Vector3(14f, 0, 20.25f), "FIRE EQUIPMENT");
            Pallet(physical, art, new Vector3(7.5f, 0, -14.9f));
            Pallet(physical, art, new Vector3(-13.1f, 0, 19.3f));
            Rack(physical, art, new Vector3(-15.6f, 0, 9.6f));
            Rack(physical, art, new Vector3(15.7f, 0, -5.2f));
            Pipe(art, "Sprinkler line", new Vector3(-7, 5.57f, -25), new Vector3(-7, 5.57f, 25), .10f, "Rusted Steel");
            Pipe(art, "Sprinkler line", new Vector3(7, 5.57f, -25), new Vector3(7, 5.57f, 25), .10f, "Rusted Steel");
            for (int z = -22; z <= 22; z += 8)
            {
                Pipe(art, "Branch pipe", new Vector3(-7, 5.57f, z), new Vector3(7, 5.57f, z), .061f, "Rusted Steel");
                Box("Saw-cut joint", art, new Vector3(0, .006f, z), new Vector3(34, .007f, .027f), "Hazard Brown", false);
            }
            for (int i = 0; i < 6; i++)
            {
                PaintStripe(art, new Vector3(-5.9f, .024f, -11.8f + .45f * i), -28, 1.1f);
                PaintStripe(art, new Vector3(6.2f, .024f, -12.8f + .45f * i), 28, 1.1f);
            }

            Spot(art, "Dock work light", new Vector3(7.5f, 5.35f, -15.6f), new Vector3(0, .4f, -11), "#FFD3A1", 9, 18, 63);
            Spot(art, "Clerestory spill", new Vector3(-13, 6.65f, 3.4f), new Vector3(-2, .2f, 8), "#C6E1E5", 14, 25, 66);
            Spot(art, "Loading bay light", new Vector3(10.2f, 6.4f, 22.8f), new Vector3(6, 0, 13), "#FFD8A6", 10, 19, 64);
            LoosePaper(art, 21, 16, 22, 190);
        }

        static void DressOutpost(Transform art, Transform physical)
        {
            Vector3 pos = new(15.9f, 0, -24.5f);
            Box("Security booth", physical, pos + new Vector3(0, 1.1f, 0), new Vector3(3.3f, 2.2f, 3.1f), "Blast Wall");
            Box("Booth canopy", art, pos + new Vector3(0, 2.26f, 0), new Vector3(3.74f, .24f, 3.55f), "Rusted Steel", false);
            Box("Shaded booth window", art, pos + new Vector3(0, 1.45f, -1.565f), new Vector3(2.4f, .65f, .05f), "Slate Glass", false);
            Sign("SECURITY", art, pos + new Vector3(0, 2.01f, -1.61f), .047f, "#E2D2AF");
            Cabinet(physical, art, new Vector3(-16.6f, 0, 27.55f), "RELAY POWER");
            Barricade(physical, art, new Vector3(-10.5f, 0, -20.3f));
            Barricade(physical, art, new Vector3(11.8f, 0, 26));
            Pallet(physical, art, new Vector3(-12.9f, 0, 14.4f));
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = new(side * 16.5f, 0, 13.5f);
                Box("Lamp footing", physical, p + new Vector3(0, .22f, 0), new Vector3(.85f, .44f, .85f), "Blast Wall");
                Pipe(art, "Floodlight mast", p + new Vector3(0, .3f, 0), p + new Vector3(0, 6.3f, 0), .22f, "Rusted Steel");
                Box("Floodlight head", art, p + new Vector3(0, 6.1f, -.22f), new Vector3(.65f, .32f, .43f), "Black", false);
                Box("Floodlight glass", art, p + new Vector3(0, 6.07f, -.46f), new Vector3(.57f, .25f, .047f), "Lamp Lens", false);
                Spot(art, "Yard floodlight", p + new Vector3(0, 6, -.55f), p + new Vector3(-side * 10, 0, -9), "#FFDCB4", 12, 26, 70);
            }

            for (int i = 0; i < 9; i++)
            {
                PaintStripe(art, new Vector3(-6f + i * 1.5f, .026f, -19.2f), -28, 1.15f);
                PaintStripe(art, new Vector3(-6f + i * 1.5f, .026f, 27.9f), 28, 1.15f);
            }

            LoosePaper(art, 16, 17, 28, 107);
        }

        static void PaintStripe(Transform parent, Vector3 position, float yaw, float length)
        {
            var line = Box("Worn road marking", parent, position, new Vector3(length, .012f, .092f), "Safety Paint", false);
            line.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        static void Shutter(Transform art, Vector3 pos, float width)
        {
            Box("Dock shutter", art, pos + new Vector3(0, 2.15f, 0), new Vector3(width, 4.3f, .12f), "Steel", false);
            for (int i = 0; i < 20; i++)
                Box("Shutter slat", art, pos + new Vector3(0, .12f + i * .2f, -.075f), new Vector3(width - .07f, .035f, .035f), "Rusted Steel", false);
            Box("Dock bumper", art, pos + new Vector3(0, .49f, -.21f), new Vector3(width + .24f, .14f, .28f), "Rubber", false);
        }

        static void Cabinet(Transform physical, Transform art, Vector3 pos, string label)
        {
            Box("Utility enclosure", physical, pos + new Vector3(0, .93f, 0), new Vector3(1.08f, 1.86f, .62f), "Rusted Steel");
            Box("Recessed panel", art, pos + new Vector3(0, 1.14f, -.32f), new Vector3(.86f, .83f, .045f), "Metal", false);
            Box("Switch lamp", art, pos + new Vector3(.23f, 1.41f, -.35f), new Vector3(.09f, .09f, .035f), "Lamp Lens", false);
            Sign(label, art, pos + new Vector3(0, 1.68f, -.35f), .024f, "#ECE0BD");
        }

        static void Rack(Transform physical, Transform art, Vector3 pos)
        {
            Box("Rack base", physical, pos + new Vector3(0, 1.15f, 0), new Vector3(1.3f, 2.3f, 3.2f), "Wood");
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Box("Upright", art, pos + new Vector3(x * .69f, 1.65f, z * 1.59f), new Vector3(.14f, 3.3f, .14f), "Rusted Steel", false);
            for (int y = 0; y < 3; y++)
                Box("Shelf edge", art, pos + new Vector3(.68f, .52f + y * 1.03f, 0), new Vector3(.12f, .14f, 3.36f), "Safety Paint", false);
            Box("Inventory bin", art, pos + new Vector3(0, 2.47f, .45f), new Vector3(.9f, .72f, .95f), "Metal", false);
        }

        static void Pallet(Transform physical, Transform art, Vector3 pos)
        {
            Box("Pallet base", physical, pos + new Vector3(0, .085f, 0), new Vector3(1.22f, .17f, 1.1f), "Wood");
            for (int i = -2; i <= 2; i++)
                Box("Pallet board", art, pos + new Vector3(i * .239f, .181f, 0), new Vector3(.197f, .045f, 1.14f), "Wood", false);
            Box("Shipping carton", physical, pos + new Vector3(-.18f, .41f, .12f), new Vector3(.64f, .43f, .61f), "Wood");
            Box("Packing tape", art, pos + new Vector3(-.18f, .632f, .12f), new Vector3(.12f, .012f, .61f), "Worn White", false);
        }

        static void Barricade(Transform physical, Transform art, Vector3 pos)
        {
            Box("Concrete barriers", physical, pos + new Vector3(0, .47f, 0), new Vector3(3.5f, .94f, .87f), "Blast Wall");
            Box("Barrier cap", art, pos + new Vector3(0, .97f, 0), new Vector3(3.58f, .095f, .61f), "Worn White", false);
            for (int i = -2; i <= 2; i++)
            {
                var mark = Box("Reflective chevron", art, pos + new Vector3(i * .57f, .62f, -.453f), new Vector3(.14f, .28f, .035f), "Safety Paint", false);
                mark.transform.localRotation = Quaternion.Euler(0, 0, -34);
            }
        }

        static void LoosePaper(Transform art, int count, float extentX, float extentZ, int seed)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float x = ((float)rng.NextDouble() * 2 - 1) * extentX;
                float z = ((float)rng.NextDouble() * 2 - 1) * extentZ;
                if (Mathf.Abs(x) < 3) x += Mathf.Sign(x) * 3.1f;
                GameObject paper = Box("Discarded manifest", art, new Vector3(x, .015f, z), new Vector3(.19f, .014f, .29f), "Paper", false);
                paper.transform.localRotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360, 0);
            }
        }

        static void Pipe(Transform art, string name, Vector3 from, Vector3 to, float diameter, string material)
        {
            var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pipe.name = name;
            pipe.transform.SetParent(art, false);
            pipe.transform.localPosition = (from + to) * .5f;
            pipe.transform.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
            pipe.transform.localScale = new Vector3(diameter, Vector3.Distance(from, to) * .5f, diameter);
            Swap(pipe.transform, material);
            UnityEngine.Object.DestroyImmediate(pipe.GetComponent<Collider>());
        }

        static void Spot(Transform art, string name, Vector3 position, Vector3 target, string color, float intensity, float range, float angle)
        {
            var light = Node(name, art, position).gameObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = Shade(color);
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.shadows = LightShadows.None;
            light.transform.LookAt(target);
        }

        static void AddAmbience(Transform parent, bool outpost)
        {
            string name = outpost ? "Outpost Wind" : "Warehouse Ventilation";
            string path = $"Assets/Audio/{name}.wav";
            if (!System.IO.File.Exists(path))
            {
                const int sampleRate = 22050;
                const int length = sampleRate * 12;
                var random = new System.Random(outpost ? 126 : 52);
                using var wave = new System.IO.BinaryWriter(System.IO.File.Create(path));
                wave.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                wave.Write(36 + length * 2);
                wave.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                wave.Write(16);
                wave.Write((short)1);
                wave.Write((short)1);
                wave.Write(sampleRate);
                wave.Write(sampleRate * 2);
                wave.Write((short)2);
                wave.Write((short)16);
                wave.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                wave.Write(length * 2);
                float slowNoise = 0;
                float airNoise = 0;
                for (int i = 0; i < length; i++)
                {
                    float t = i / (float)sampleRate;
                    float noise = (float)random.NextDouble() * 2 - 1;
                    slowNoise += (noise - slowNoise) * .026f;
                    airNoise += (noise - airNoise) * .18f;
                    float envelope = Mathf.Clamp01(Mathf.Min(t, 12 - t) / .65f);
                    float calmOrGust = .48f + .26f * Mathf.Sin(1.1f * t) + .14f * Mathf.Cos(2.6f * t);
                    float ventilation = .052f * Mathf.Sin(2 * Mathf.PI * 59 * t) +
                        .016f * Mathf.Sin(2 * Mathf.PI * 118 * t);
                    float sample = outpost
                        ? calmOrGust * (slowNoise * .53f + airNoise * .11f)
                        : ventilation + slowNoise * .14f + airNoise * .051f;
                    wave.Write((short)(sample * envelope * short.MaxValue));
                }
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var source = Node(name, parent, Vector3.zero).gameObject.AddComponent<AudioSource>();
            source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            source.playOnAwake = true;
            source.loop = true;
            source.volume = outpost ? .48f : .34f;
            source.spatialBlend = 0;
        }
    }
}
