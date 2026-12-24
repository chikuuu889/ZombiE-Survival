using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastStand
{
    public sealed class FieldDisplay : MonoBehaviour
    {
        [Serializable]
        public sealed class Hud
        {
            public GameObject Root;
            public Text Sector, Objective, Wave, Health, Magazine, Reserve, Prompt, Hit, ExitDistance;
            public Image HealthFill;
            public RectTransform ReloadFill;
            public GameObject ReloadMeter;
            public CanvasGroup DamageFlash;
        }

        [Serializable]
        public sealed class TitleMenu
        {
            public GameObject Root, ControlsPanel;
            public Button Begin, Controls, Quit;
        }

        [Serializable]
        public sealed class ResultsMenu
        {
            public GameObject Root;
            public Text Location, Heading, Details, PrimaryLabel;
            public Button Primary, Restart, MainMenu;
        }

        [SerializeField] Mission mission;
        [SerializeField] Hud hud;
        [SerializeField] TitleMenu title;
        [SerializeField] ResultsMenu results;

        const float DamageFlashSeconds = .24f;
        static readonly Color LowHealth = new(.82f, .32f, .23f);
        static readonly Color Healthy = new(.85f, .76f, .52f);

        RectTransform canvasRect;
        Mission.State? displayedState;
        Action primaryAction;

        public void Configure(Mission levelMission, Hud hudView, TitleMenu titleView, ResultsMenu resultsView)
        {
            mission = levelMission;
            hud = hudView;
            title = titleView;
            results = resultsView;
        }

        void Awake()
        {
            canvasRect = (RectTransform)transform;
            title.Begin.onClick.AddListener(mission.Begin);
            title.Controls.onClick.AddListener(ToggleControls);
            title.Quit.onClick.AddListener(mission.Quit);
            results.Primary.onClick.AddListener(ActivatePrimary);
            results.Restart.onClick.AddListener(mission.Restart);
            results.MainMenu.onClick.AddListener(mission.MainMenu);
        }

        void Start()
        {
            hud.Sector.text = mission.Location;
            title.ControlsPanel.SetActive(false);
            ShowState(mission.Current);
        }

        void LateUpdate()
        {
            if (displayedState != mission.Current)
                ShowState(mission.Current);

            // The EventSystem handles submit when a button already has focus.
            if (EventSystem.current?.currentSelectedGameObject == null &&
                Keyboard.current?.enterKey.wasPressedThisFrame == true)
                ActivatePrimary();

            if (mission.Current == Mission.State.Playing)
                UpdateHud();
        }

        void ShowState(Mission.State state)
        {
            displayedState = state;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);

            title.Root.SetActive(state == Mission.State.Title);
            hud.Root.SetActive(state == Mission.State.Playing);
            results.Root.SetActive(state != Mission.State.Title && state != Mission.State.Playing);
            primaryAction = null;

            switch (state)
            {
                case Mission.State.Title:
                    primaryAction = mission.Begin;
                    break;
                case Mission.State.Paused:
                    SetResults("Paused", "Resume", mission.Resume, "Esc to resume, or restart this sector.", true, true);
                    break;
                case Mission.State.Lost:
                    SetResults("You were overrun", "Retry sector", mission.Restart, SectorResult(), false, true);
                    break;
                case Mission.State.Extracted:
                    SetResults("Warehouse secured", "Deploy to outpost", mission.Continue, SectorResult(), false, true);
                    break;
                case Mission.State.Won:
                    SetResults("Extraction complete", "Return to title", mission.MainMenu, SectorResult(), false, false);
                    break;
            }
        }

        void SetResults(string heading, string buttonLabel, Action action, string details, bool showRestart, bool showMenu)
        {
            results.Location.text = mission.Location;
            results.Heading.text = heading;
            results.Details.text = details;
            results.PrimaryLabel.text = buttonLabel;
            primaryAction = action;
            results.Restart.gameObject.SetActive(showRestart);
            results.MainMenu.gameObject.SetActive(showMenu);
        }

        string SectorResult()
        {
            var elapsed = TimeSpan.FromSeconds(mission.Elapsed);
            return $"{mission.Waves.Kills} / {mission.Waves.Total} infected cleared   ·   {elapsed:mm\\:ss}";
        }

        void UpdateHud()
        {
            var player = mission.Player;
            var rifle = player.Rifle;
            var waves = mission.Waves;
            SetText(hud.Objective, waves.Cleared ? "Reach extraction" : "Survive the infected");
            SetText(hud.Wave, waves.Cleared ? "Extraction is open" : waves.Left == 0
                ? $"Next wave in {Mathf.CeilToInt(waves.Countdown)}s"
                : $"Wave {waves.WaveNumber} of {waves.WaveCount}   ·   {waves.Left} left");

            SetText(hud.Health, $"{player.Health}");
            SetMeter(hud.HealthFill.rectTransform, (float)player.Health / SurvivorController.MaxHealth);
            hud.HealthFill.color = player.Health <= 30 ? LowHealth : Healthy;
            SetText(hud.Magazine, $"{rifle.Magazine:00}");
            SetText(hud.Reserve, $"/ {rifle.Reserve}");
            hud.ReloadMeter.SetActive(rifle.IsReloading);
            SetMeter(hud.ReloadFill, rifle.ReloadProgress);
            hud.DamageFlash.alpha = .7f * Mathf.Clamp01(1 - (Time.time - player.LastHurt) / DamageFlashSeconds);

            hud.Hit.transform.parent.gameObject.SetActive(Time.time < rifle.HitUntil);
            SetText(hud.Hit, rifle.LastHitWasKill ? "Eliminated" : "Hit");
            string hint = Time.time < mission.NoticeUntil ? mission.Notice :
                mission.CacheNearby ? "E   Resupply" :
                rifle.Magazine + rifle.Reserve == 0 ? "Find the ammo cache" :
                rifle.Magazine == 0 && !rifle.IsReloading ? "R   Reload" : "";
            SetText(hud.Prompt, hint);
            hud.Prompt.transform.parent.gameObject.SetActive(hint.Length > 0);
            UpdateExitMarker(waves.Cleared);
        }

        void UpdateExitMarker(bool open)
        {
            Vector3 point = mission.Player.View.WorldToViewportPoint(mission.Exit + Vector3.up * 2.4f);
            bool visible = open && point.z > 0;
            var marker = hud.ExitDistance.rectTransform.parent as RectTransform;
            marker.gameObject.SetActive(visible);
            if (!visible) return;

            Vector2 size = canvasRect.rect.size;
            float x = Mathf.Clamp(point.x * size.x, 101, Mathf.Max(101, size.x - 101));
            float y = Mathf.Clamp(point.y * size.y, 125, Mathf.Max(125, size.y - 120));
            marker.anchoredPosition = new Vector2(x, y);
            float distance = (mission.Player.transform.position - mission.Exit).WithoutHeight().magnitude;
            SetText(hud.ExitDistance, $"Extraction   {Mathf.RoundToInt(distance)} m");
        }

        void ToggleControls() => title.ControlsPanel.SetActive(!title.ControlsPanel.activeSelf);
        void ActivatePrimary() => primaryAction?.Invoke();

        static void SetMeter(RectTransform fill, float value) =>
            fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1);

        static void SetText(Text label, string value)
        {
            if (label.text != value)
                label.text = value;
        }
    }
}
