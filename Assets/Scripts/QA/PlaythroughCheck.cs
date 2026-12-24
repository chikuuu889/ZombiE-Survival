#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using LastStand;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LastStandEditor
{
    [InitializeOnLoad]
    public sealed class PlaythroughCheck : MonoBehaviour
    {
        const string PendingKey = "LastStand.RunPlaythrough";
        const string Evidence = "Portfolio";
        const string ResultsPath = Evidence + "/Playthrough-results.txt";
        const int CaptureWidth = 1280;
        const int CaptureHeight = 720;
        const int CaptureRate = 30;

        MediaEncoder encoder;
        RenderTexture scaled;
        Texture2D frame;
        string screenshot;
        bool capture;
        int frames;
        int runtimeErrors;
        Mission mission;
        bool inputOnly;
        Keyboard testKeyboard;
        Mouse testMouse;

        static PlaythroughCheck()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                int run = SessionState.GetInt(PendingKey, 0);
                if (state != PlayModeStateChange.EnteredPlayMode || run == 0) return;
                SessionState.EraseInt(PendingKey);
                Mission.EditorCheckActive = run == 1;
                var check = new GameObject("Last Stand playthrough check");
                DontDestroyOnLoad(check);
                check.AddComponent<PlaythroughCheck>().inputOnly = run == 2;
            };
        }

        [MenuItem("Last Stand/Verify Both Levels and Capture", priority = 2)]
        static void Launch() => EnterPlayMode(1);

        [MenuItem("Last Stand/Verify Keyboard and Mouse Bindings", priority = 3)]
        static void LaunchInputCheck() => EnterPlayMode(2);

        static void EnterPlayMode(int run)
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene($"Assets/Scenes/{Mission.WarehouseScene}.unity");
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            SessionState.SetInt(PendingKey, run);
            EditorApplication.isPlaying = true;
        }

        void Start()
        {
            Directory.CreateDirectory(Evidence);
            if (inputOnly)
            {
                StartCoroutine(CheckInput());
                return;
            }
            File.WriteAllText(ResultsPath, "Last Stand playthrough check" + Environment.NewLine);
            Application.logMessageReceived += OnLog;
            StartCoroutine(Record());
            StartCoroutine(Run());
        }

        IEnumerator CheckInput()
        {
            const string report = Evidence + "/Input-results.txt";
            File.WriteAllText(report, "Last Stand Input System verification" + Environment.NewLine);
            yield return null;
            mission = FindFirstObjectByType<Mission>();
            testKeyboard = InputSystem.AddDevice<Keyboard>();
            testMouse = InputSystem.AddDevice<Mouse>();

            yield return Tap(Key.Enter);
            Check(mission.Current == Mission.State.Playing, "Enter starts the Warehouse");
            var player = mission.Player;
            Vector3 origin = player.transform.position;
            yield return Tap(Key.W, .25f);
            Check(player.transform.position.z > origin.z + .7f, "W moves forward");
            yield return Tap(Key.S, .25f);
            Check(player.transform.position.z < origin.z + .55f, "S moves backward");
            yield return Tap(Key.D, .25f);
            Check(player.transform.position.x > origin.x + .7f, "D moves right");
            yield return Tap(Key.A, .25f);
            Check(player.transform.position.x < origin.x + .55f, "A moves left");

            Vector3 forward = player.View.transform.forward;
            InputSystem.QueueStateEvent(testMouse, new MouseState { delta = new Vector2(90, 0) });
            yield return new WaitForSecondsRealtime(.05f);
            Check(Vector3.Angle(forward, player.View.transform.forward) > 5, "Mouse delta turns the view");

            yield return Tap(Key.Escape);
            Check(mission.Current == Mission.State.Paused && Time.timeScale == 0, "Escape pauses");
            yield return Tap(Key.Escape);
            Check(mission.Current == Mission.State.Playing && Time.timeScale == 1, "Escape resumes");

            int before = player.Rifle.Magazine;
            InputSystem.QueueStateEvent(testMouse, new MouseState().WithButton(MouseButton.Left, true));
            yield return new WaitForSecondsRealtime(.08f);
            InputSystem.QueueStateEvent(testMouse, new MouseState());
            yield return new WaitForSecondsRealtime(.05f);
            Check(player.Rifle.Magazine < before, "Left mouse button fires");
            yield return Tap(Key.R);
            Check(player.Rifle.IsReloading, "R starts reloading");
            yield return new WaitForSecondsRealtime(1.35f);
            Check(player.Rifle.Magazine == FieldRifle.Capacity && player.Rifle.Reserve < FieldRifle.StartingReserve,
                "Reload restores the magazine from reserve");
            yield return WalkTo(mission.Cache + Vector3.back * 1.5f);
            Check(mission.CacheNearby, "Survivor reaches the ammunition cache");
            yield return Tap(Key.E);
            Check(player.Rifle.Reserve == FieldRifle.StartingReserve, "E at the cache replenishes the reserve");
            File.AppendAllText(report, "COMPLETE" + Environment.NewLine);
            EditorApplication.isPlaying = false;

            void Check(bool passed, string description)
            {
                File.AppendAllText(report, (passed ? "PASS: " : "FAIL: ") + description + Environment.NewLine);
                if (!passed) throw new InvalidOperationException(description);
            }
        }

        IEnumerator Tap(Key pressed, float hold = .09f)
        {
            InputSystem.QueueStateEvent(testKeyboard, new KeyboardState(pressed));
            yield return new WaitForSecondsRealtime(hold);
            InputSystem.QueueStateEvent(testKeyboard, new KeyboardState());
            yield return new WaitForSecondsRealtime(.075f);
        }

        void OnLog(string line, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            runtimeErrors++;
            Append($"ERROR: {line}");
            capture = false;
        }

        IEnumerator Run()
        {
            yield return null;
            mission = FindFirstObjectByType<Mission>();
            Require(mission != null && mission.Current == Mission.State.Title, "Title loads from Warehouse");
            screenshot = "01-title.png";
            yield return new WaitForSecondsRealtime(.35f);
            mission.Begin();

            SurvivorController player = mission.Player;
            Vector3 spawn = player.transform.position;
            Require(Mathf.Abs(spawn.z + 18) < .15f && player.Health == 100, "QA-01 Warehouse spawn and health");
            yield return Drive(Vector2.up, .32f);
            Require(player.transform.position.z > spawn.z + 1, "QA-02 forward motion");
            yield return Drive(Vector2.down, .32f);
            yield return Drive(Vector2.right, .38f);
            Require(player.transform.position.x > spawn.x + 1, "QA-02 strafe");
            yield return Drive(Vector2.left, .38f);
            yield return Drive(Vector2.down, 2.1f);
            Require(player.transform.position.z > -26.8f && player.transform.position.y > -.1f, "QA-02 floor and wall collision");

            Vector3 old = player.View.transform.forward;
            player.Step(Vector2.zero, new Vector2(240, 0), Time.deltaTime);
            Require(Vector3.Angle(old, player.View.transform.forward) > 18, "QA-03 shoulder camera mouse rotation");
            player.AimAt(Vector3.up * 6 + player.transform.position + Vector3.forward * 12);
            var rifle = player.Rifle;
            Require(rifle.TryFire() && !rifle.TryFire(), "QA-07 shot interval rejects a second shot in the same frame");
            while (rifle.Magazine > 0)
            {
                rifle.TryFire();
                yield return null;
            }

            yield return new WaitForSeconds(.2f);
            Require(!rifle.TryFire() && rifle.Magazine == 0, "QA-06 empty magazine blocks shots");
            Require(rifle.StartReload() && !rifle.TryFire() && !rifle.StartReload(), "QA-07 reload blocks shots and duplicate reload");
            yield return new WaitForSeconds(1.21f);
            Require(rifle.Magazine == FieldRifle.Capacity && rifle.Reserve == FieldRifle.StartingReserve - FieldRifle.Capacity,
                "QA-07 reload transfers correct reserve rounds");

            float beforeApproach = Time.time;
            while (mission.Waves.Living.Count == 0 && Time.time < beforeApproach + 4) yield return null;
            Require(mission.Waves.Living.Count > 0, "QA-08 wave spawns active infected");
            var enemy = mission.Waves.Living[0];
            float startDistance = Distance(player.transform.position, enemy.transform.position);
            yield return new WaitForSeconds(2.25f);
            float newDistance = Distance(player.transform.position, enemy.transform.position);
            Require(newDistance < startDistance - 1, "QA-08 infected navigates toward player");
            Require(player.Health == 100, "QA-09 infected cannot hit outside melee range");
            var obstaclePath = new NavMeshPath();
            Require(NavMesh.CalculatePath(new Vector3(-8, 0, 13), new Vector3(-8, 0, -4), NavMesh.AllAreas, obstaclePath) &&
                obstaclePath.status == NavMeshPathStatus.PathComplete && obstaclePath.corners.Length >= 3,
                "QA-08 baked path routes around Warehouse freight");

            float deathDeadline = Time.time + 28;
            int attacks = 0;
            int previousHealth = player.Health;
            float lastAttack = -100;
            while (mission.Current == Mission.State.Playing && Time.time < deathDeadline)
            {
                if (player.Health < previousHealth)
                {
                    if (attacks == 1 && mission.Waves.Living.Count == 1)
                        Require(Time.time - lastAttack >= 1, "QA-09 enemy attack respects cooldown");
                    attacks++;
                    previousHealth = player.Health;
                    lastAttack = Time.time;
                }
                yield return null;
            }

            Require(attacks > 0 && mission.Current == Mission.State.Lost && player.Health == 0, "QA-09/QA-10 attacks lead to game over");
            float lastHurt = player.LastHurt;
            yield return new WaitForSecondsRealtime(.4f);
            Require(player.LastHurt == lastHurt, "QA-10 health stays at zero after death");
            screenshot = "05-game-over.png";

            mission.Restart();
            yield return null;
            yield return null;
            mission = FindFirstObjectByType<Mission>();
            Require(mission.Current == Mission.State.Playing && mission.Player.Health == 100 && mission.Waves.Kills == 0 &&
                mission.Player.Rifle.Magazine == FieldRifle.Capacity && Distance(mission.Player.transform.position, spawn) < .5f,
                "QA-14 restart resets health, ammo, position and waves");

            BeginCapture();

            yield return FightAndExtract(5, 2, "02-warehouse.png");
            Require(mission.Current == Mission.State.Extracted, "QA-12 Warehouse extraction opens transition screen");
            screenshot = "03-warehouse-secured.png";
            yield return new WaitForSecondsRealtime(1.65f);

            mission.Continue();
            yield return null;
            yield return null;
            mission = FindFirstObjectByType<Mission>();
            Require(SceneManager.GetActiveScene().name == Mission.OutpostScene && mission.Outpost &&
                Mathf.Abs(mission.Player.transform.position.z + 24) < .3f && mission.Waves.Total == 10,
                "QA-13 correct Outpost scene, fresh spawn and higher enemy count");
            yield return TestRange();
            yield return FightAndExtract(10, 3, "04-outpost.png");
            Require(mission.Current == Mission.State.Won, "QA-12 Outpost extraction completes the campaign");
            screenshot = "06-extraction-complete.png";
            yield return new WaitForSecondsRealtime(2.1f);
            capture = false;

            Require(runtimeErrors == 0, "Unity Play Mode logged zero errors or exceptions");
            Require(frames > 100, $"Gameplay recording captured {frames} frames");
            CloseEncoder();
            Append("COMPLETE: full two-level playthrough, restart and capture.");
            EditorApplication.isPlaying = false;
        }

        IEnumerator TestRange()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<ZombieAgent>("Assets/Prefabs/Infected.prefab");
            var target = Instantiate(prefab, new Vector3(0, 0, 27), Quaternion.identity);
            yield return null;
            mission.Player.AimAt(target.AimPoint);
            Physics.SyncTransforms();
            float distance = Vector3.Distance(mission.Player.View.transform.position, target.AimPoint);
            int health = target.Health;
            Require(distance > FieldRifle.Range && mission.Player.Rifle.TryFire() && target.Health == health,
                "QA-05 a shot cannot damage a target beyond rifle range");
            Destroy(target.gameObject);
        }

        IEnumerator FightAndExtract(int total, int waves, string image)
        {
            var player = mission.Player;
            var rifle = player.Rifle;
            bool observedHit = false;
            bool saved = false;
            float deadline = Time.time + 80;
            while (!mission.Waves.Cleared && Time.time < deadline && mission.Current == Mission.State.Playing)
            {
                ZombieAgent best = null;
                float closest = float.PositiveInfinity;
                foreach (ZombieAgent enemy in mission.Waves.Living)
                {
                    float distance = Distance(enemy.transform.position, player.transform.position);
                    if (distance < closest)
                    {
                        closest = distance;
                        best = enemy;
                    }
                }

                if (best != null)
                {
                    player.AimAt(best.AimPoint);
                    if (closest < 3.6f)
                        player.Step(Vector2.down, Vector2.zero, Time.deltaTime);
                    int before = best.Health;
                    if (rifle.Magazine == 0) rifle.StartReload();
                    else if (closest < 9)
                    {
                        Ray reticle = player.View.ViewportPointToRay(new Vector3(.5f, .5f));
                        if (Physics.Raycast(reticle, out var hit, FieldRifle.Range, (1 << 0) | (1 << 9)) &&
                            hit.collider.GetComponentInParent<ZombieAgent>() == best)
                            rifle.TryFire();
                    }
                    if (best.Health < before && !observedHit)
                    {
                        Require(rifle.HitUntil > Time.time, "QA-04 a valid raycast reduces health and raises hit feedback");
                        observedHit = true;
                    }

                    if (closest < 8 && closest > 3 && observedHit && !saved)
                    {
                        screenshot = image;
                        saved = true;
                    }
                }

                yield return null;
            }

            Require(mission.Current == Mission.State.Playing && mission.Waves.Kills == total &&
                mission.Waves.WaveNumber == waves && mission.Waves.Left == 0 && observedHit,
                $"QA-11 {mission.Location} clears all {total} enemies in {waves} waves");
            if (!saved) screenshot = image;
            yield return WalkTo(mission.Exit);
        }

        IEnumerator WalkTo(Vector3 destination)
        {
            var player = mission.Player;
            var path = new NavMeshPath();
            bool pathAvailable = NavMesh.SamplePosition(player.transform.position, out var start, 1.0f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(start.position, destination, NavMesh.AllAreas, path) &&
                path.status == NavMeshPathStatus.PathComplete;
            if (!pathAvailable) throw new InvalidOperationException("Objective is unreachable on the baked navigation surface.");
            if (!inputOnly) Append("PASS: Extraction reachable on the baked navigation surface");
            float deadline = Time.time + 35;
            foreach (var corner in path.corners)
            {
                while (Distance(player.transform.position, corner) > .65f && mission.Current == Mission.State.Playing &&
                    Time.time < deadline)
                {
                    Vector3 dir = corner - player.transform.position;
                    dir.y = 0;
                    float desired = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    float offset = Mathf.DeltaAngle(player.transform.eulerAngles.y, desired);
                    player.Step(Vector2.up, new Vector2(offset / .115f, 0), Time.deltaTime);
                    yield return null;
                }
            }
        }

        IEnumerator Drive(Vector2 direction, float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                mission.Player.Step(direction, Vector2.zero, Time.deltaTime);
                yield return null;
            }
        }

        void BeginCapture()
        {
            encoder = new MediaEncoder(Path.GetFullPath(Evidence + "/Last Stand - Both Levels.mp4"),
                new VideoTrackAttributes
                {
                    width = CaptureWidth,
                    height = CaptureHeight,
                    frameRate = new MediaRational(CaptureRate),
                    includeAlpha = false
                });
            Time.captureFramerate = CaptureRate;
            capture = true;
        }

        IEnumerator Record()
        {
            scaled = new RenderTexture(CaptureWidth, CaptureHeight, 0, RenderTextureFormat.ARGB32);
            frame = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGBA32, false);
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                if (!capture && string.IsNullOrEmpty(screenshot)) continue;

                Texture2D source = ScreenCapture.CaptureScreenshotAsTexture();
                if (!string.IsNullOrEmpty(screenshot))
                {
                    File.WriteAllBytes(Path.Combine(Evidence, screenshot), source.EncodeToPNG());
                    screenshot = null;
                }

                if (!capture)
                {
                    Destroy(source);
                    continue;
                }

                var original = RenderTexture.active;
                Graphics.Blit(source, scaled);
                RenderTexture.active = scaled;
                frame.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0, false);
                RenderTexture.active = original;
                Destroy(source);

                if (!encoder.AddFrame(frame))
                    throw new IOException("Unity MediaEncoder rejected a gameplay frame.");
                frames++;
            }
        }

        void CloseEncoder()
        {
            encoder?.Dispose();
            encoder = null;
            Time.captureFramerate = 0;
        }

        void OnDestroy()
        {
            Mission.EditorCheckActive = false;
            if (testKeyboard != null && testKeyboard.added) InputSystem.RemoveDevice(testKeyboard);
            if (testMouse != null && testMouse.added) InputSystem.RemoveDevice(testMouse);
            CloseEncoder();
            Application.logMessageReceived -= OnLog;
            Destroy(scaled);
            Destroy(frame);
        }

        static float Distance(Vector3 a, Vector3 b)
        {
            var difference = a - b;
            difference.y = 0;
            return difference.magnitude;
        }

        static void Require(bool passed, string test)
        {
            if (!passed) throw new InvalidOperationException($"FAIL: {test}");
            Append($"PASS: {test}");
        }

        static void Append(string message) => File.AppendAllText(ResultsPath, message + Environment.NewLine);
    }
}
#endif
