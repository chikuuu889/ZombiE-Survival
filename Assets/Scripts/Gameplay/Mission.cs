using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace LastStand
{
    public sealed class Mission : MonoBehaviour
    {
        public enum State { Title, Playing, Paused, Lost, Extracted, Won }

        [SerializeField] bool outpost;
        [SerializeField] SurvivorController player;
        [SerializeField] WaveDirector waves;
        [SerializeField] Transform extraction;
        [SerializeField] GameObject lockedBeacon;
        [SerializeField] GameObject readyBeacon;
        [SerializeField] Transform ammoCache;
        [SerializeField] Transform titleCamera;

        public const string WarehouseScene = "Level_01_Warehouse";
        public const string OutpostScene = "Level_02_MilitaryOutpost";
        public State Current { get; private set; }
        public SurvivorController Player => player;
        public WaveDirector Waves => waves;
        public bool Outpost => outpost;
        public string Location => outpost ? "Military Outpost" : "Abandoned Warehouse";
        public Vector3 Exit => extraction.position;
        public Vector3 Cache => ammoCache.position;
        public float NoticeUntil { get; private set; }
        public string Notice { get; private set; }
        public float Elapsed { get; private set; }
        public bool CacheNearby => (player.transform.position - Cache).WithoutHeight().sqrMagnitude < 6.25f;

        static bool skipTitle;
#if UNITY_EDITOR
        internal static bool EditorCheckActive { get; set; }
#endif
        bool loading;
        bool beaconReady;

        public void Configure(bool isOutpost, SurvivorController survivor, WaveDirector director,
            Transform exit, GameObject locked, GameObject ready, Transform cache)
        {
            outpost = isOutpost;
            player = survivor;
            waves = director;
            extraction = exit;
            lockedBeacon = locked;
            readyBeacon = ready;
            ammoCache = cache;
        }

        void Awake()
        {
            Application.targetFrameRate = 90;
            QualitySettings.vSyncCount = 0;
        }

        void Start()
        {
            if (skipTitle || outpost) Begin();
            else
            {
                Change(State.Title);
                if (titleCamera != null)
                    player.View.transform.SetPositionAndRotation(titleCamera.position, titleCamera.rotation);
            }
            skipTitle = false;
        }

        public void SetTitleCamera(Transform cameraPosition) => titleCamera = cameraPosition;

        public void Begin()
        {
            if (Current == State.Playing) return;
            player.ResetToSpawn();
            Change(State.Playing);
            waves.Begin(player);
        }

        void Update()
        {
#if UNITY_EDITOR
            if (EditorCheckActive)
            {
                TickMission(false);
                return;
            }
#endif
            TickMission(true);
        }

        void TickMission(bool readInput)
        {
            var keyboard = Keyboard.current;
            if (readInput && keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                if (Current == State.Playing) Change(State.Paused);
                else if (Current == State.Paused) Change(State.Playing);
                return;
            }

            if (Current != State.Playing) return;
            if (!player.Alive)
            {
                Change(State.Lost);
                return;
            }

            Elapsed += Time.deltaTime;
            if (readInput) player.ReadInput();
            waves.Tick();

            if (readInput && keyboard?.eKey.wasPressedThisFrame == true) UseCache();
            if (waves.Cleared && !beaconReady)
            {
                beaconReady = true;
                lockedBeacon.SetActive(false);
                readyBeacon.SetActive(true);
            }

            if (beaconReady && (player.transform.position - Exit).WithoutHeight().sqrMagnitude < 2.5f)
                Change(outpost ? State.Won : State.Extracted);
        }

        void OnApplicationFocus(bool focused)
        {
#if UNITY_EDITOR
            if (EditorCheckActive) return;
#endif
            if (Application.isPlaying && !focused && Current == State.Playing)
                Change(State.Paused);
        }

        void OnDestroy()
        {
            Time.timeScale = 1;
            FreeCursor();
        }

        public void Resume()
        {
            if (Current == State.Paused) Change(State.Playing);
        }

        public void Restart() => Load(outpost ? OutpostScene : WarehouseScene, true);
        public void Continue() => Load(OutpostScene, true);
        public void MainMenu() => Load(WarehouseScene, false);

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public bool UseCache()
        {
            if (!CacheNearby || Current != State.Playing) return false;
            bool stocked = player.Rifle.Restock();
            Notice = stocked ? "Reserve ammo refilled" : "Reserve already full";
            NoticeUntil = Time.time + 2;
            return stocked;
        }

        void Load(string scene, bool play)
        {
            if (loading) return;
            loading = true;
            skipTitle = play;
            Time.timeScale = 1;
            SceneManager.LoadScene(scene);
        }

        void Change(State state)
        {
            Current = state;
            bool active = state == State.Playing;
            Time.timeScale = active ? 1 : 0;
            if (active)
            {
                player.RequireTriggerRelease();
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else FreeCursor();
        }

        static void FreeCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
