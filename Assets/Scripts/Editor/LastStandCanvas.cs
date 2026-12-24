using System;
using System.Linq;
using LastStand;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LastStandEditor
{
    public static partial class LastStandProject
    {
        static readonly Color PanelInk = new(.09f, .10f, .08f, .96f);
        static readonly Color HudInk = new(.09f, .10f, .08f, .90f);
        static readonly Color MutedText = new(.77f, .75f, .68f);
        static readonly Color LightText = new(.96f, .92f, .83f);
        static readonly Color Gold = new(.85f, .68f, .45f);
        static readonly Color DarkButton = new(.19f, .20f, .17f);
        static readonly Vector2 Center = new(.5f, .5f);
        static readonly Vector2 TopLeft = new(0, 1);
        static readonly Vector2 TopRight = Vector2.one;
        static readonly Vector2 BottomRight = new(1, 0);
        static readonly Vector2 BottomCenter = new(.5f, 0);

        [MenuItem("Last Stand/Install Canvas UI in Both Levels", priority = 4)]
        static void InstallCanvas()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            foreach (string path in new[] { Warehouse, Outpost })
            {
                var scene = EditorSceneManager.OpenScene(path);
                var mission = UnityEngine.Object.FindFirstObjectByType<Mission>();
                if (mission == null)
                    throw new InvalidOperationException($"No Mission component was found in {path}.");

                WireCanvas(mission);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException($"Could not save Canvas UI in {path}.");
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(Warehouse);
            Debug.Log("Canvas UI saved in both levels.");
        }

        static void WireCanvas(Mission mission)
        {
            var existingCanvas = mission.gameObject.scene.GetRootGameObjects()
                .Select(root => root.GetComponent<Canvas>())
                .FirstOrDefault(canvas => canvas != null && canvas.GetComponent<Mission>() == null &&
                    canvas.GetComponent<FieldDisplay>() != null);
            if (existingCanvas != null) return;

            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Create Last Stand Canvas");
            canvasObject.layer = 5;
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1;

            var root = canvasObject.GetComponent<RectTransform>();
            var hud = BuildHud(root, mission.Location);
            var title = BuildTitle(root);
            var results = BuildResults(root);
            var display = Undo.AddComponent<FieldDisplay>(canvasObject);
            display.Configure(mission, hud, title, results);
            EditorUtility.SetDirty(display);

            SetupEventSystem();
            var oldDisplay = mission.GetComponent<FieldDisplay>();
            if (oldDisplay != null) Undo.DestroyObjectImmediate(oldDisplay);
            var oldDocument = mission.GetComponent("UIDocument");
            if (oldDocument != null)
            {
                Undo.DestroyObjectImmediate(oldDocument);
                var legacyCanvas = mission.GetComponent<Canvas>();
                if (legacyCanvas != null && mission.transform.childCount == 0)
                    Undo.DestroyObjectImmediate(legacyCanvas);
            }

            hud.Root.SetActive(mission.Outpost);
            title.Root.SetActive(!mission.Outpost);
            results.Root.SetActive(false);
            Selection.activeGameObject = canvasObject;
        }

        static void SetupEventSystem()
        {
            const string inputPath = "Assets/InputSystem_Actions.inputactions";
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(inputPath);
            var inputs = AssetDatabase.LoadAllAssetsAtPath(inputPath).OfType<InputActionReference>()
                .Where(reference => reference.action?.actionMap.name == "UI")
                .GroupBy(reference => reference.action.name)
                .ToDictionary(group => group.Key, group => group.First());
            if (actions == null || !new[] { "Point", "Click", "Navigate", "Submit", "Cancel" }.All(inputs.ContainsKey))
                throw new InvalidOperationException("The project's UI input actions are missing.");

            EventSystem events = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (events == null)
            {
                var obj = new GameObject("EventSystem", typeof(EventSystem));
                Undo.RegisterCreatedObjectUndo(obj, "Create input EventSystem");
                events = obj.GetComponent<EventSystem>();
            }

            var input = events.GetComponent<InputSystemUIInputModule>();
            if (input == null) input = Undo.AddComponent<InputSystemUIInputModule>(events.gameObject);
            input.actionsAsset = actions;
            input.point = inputs["Point"];
            input.leftClick = inputs["Click"];
            input.move = inputs["Navigate"];
            input.submit = inputs["Submit"];
            input.cancel = inputs["Cancel"];
            EditorUtility.SetDirty(input);
        }

        static FieldDisplay.Hud BuildHud(RectTransform canvas, string location)
        {
            var root = Overlay("HUD", canvas);
            var objective = Panel("Objective Panel", root, TopLeft, TopLeft, new Vector2(26, -24), new Vector2(310, 100), HudInk);
            DrawImage("Accent", objective, TopLeft, TopLeft, Vector2.zero, new Vector2(2, 100), Gold);
            var health = Panel("Health Panel", root, Vector2.zero, Vector2.zero, new Vector2(26, 24), new Vector2(177, 60), HudInk);
            var ammo = Panel("Ammo Panel", root, BottomRight, BottomRight, new Vector2(-26, 24), new Vector2(177, 80), HudInk);
            PlaceLabel("Health Caption", "Health", health, TopLeft, TopLeft, new Vector2(14, -8), new Vector2(88, 24), 14, Gold, true);
            PlaceLabel("Weapon Name", "Field rifle", ammo, TopLeft, TopLeft, new Vector2(14, -8), new Vector2(140, 22), 14, Gold, true);

            var healthFill = CreateMeter("Health Bar", health, new Vector2(14, 11), out _);
            var reloadFill = CreateMeter("Reload Progress", ammo, new Vector2(14, 10), out var reload);
            var crosshair = Place("Crosshair", root, Center, Center, Vector2.zero, new Vector2(24, 24));
            DrawImage("Left", crosshair, Center, Center, new Vector2(-9, 0), new Vector2(6, 2), LightText);
            DrawImage("Right", crosshair, Center, Center, new Vector2(9, 0), new Vector2(6, 2), LightText);
            DrawImage("Top", crosshair, Center, Center, new Vector2(0, 9), new Vector2(2, 6), LightText);
            DrawImage("Bottom", crosshair, Center, Center, new Vector2(0, -9), new Vector2(2, 6), LightText);
            DrawImage("Center", crosshair, Center, Center, Vector2.zero, new Vector2(2, 2), LightText);

            var exitMarker = Panel("Extraction Marker", root, Vector2.zero, Center, Vector2.zero, new Vector2(150, 28), HudInk);
            var hit = Panel("Hit Feedback", root, Center, Center, new Vector2(0, -38), new Vector2(142, 26), HudInk);
            var prompt = Panel("Interaction Hint", root, BottomCenter, BottomCenter, new Vector2(0, 70), new Vector2(260, 29), HudInk);
            var damageRoot = Overlay("Damage Flash", root);
            var damage = damageRoot.gameObject.AddComponent<CanvasGroup>();
            damage.alpha = 0;
            damage.blocksRaycasts = false;
            damage.interactable = false;
            var red = new Color(.75f, .29f, .20f);
            DrawStretchImage("Damage Top", damageRoot, new Vector2(0, 1), Vector2.one, new Vector2(0, -6), Vector2.zero, red);
            DrawStretchImage("Damage Bottom", damageRoot, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 6), red);
            DrawStretchImage("Damage Left", damageRoot, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(6, 0), red);
            DrawStretchImage("Damage Right", damageRoot, new Vector2(1, 0), Vector2.one, new Vector2(-6, 0), Vector2.zero, red);

            var view = new FieldDisplay.Hud
            {
                Root = root.gameObject,
                Sector = PlaceLabel("Sector Name", location, objective, TopLeft, TopLeft, new Vector2(17, -11), new Vector2(276, 21), 14, Gold, true),
                Objective = PlaceLabel("Objective", "Survive the infected", objective, TopLeft, TopLeft, new Vector2(17, -31), new Vector2(276, 29), 22, LightText, true),
                Wave = PlaceLabel("Wave Status", "Next wave in 3s", objective, TopLeft, TopLeft, new Vector2(17, -66), new Vector2(276, 20), 15, MutedText),
                Health = PlaceLabel("Health Value", "100", health, TopRight, TopRight, new Vector2(-14, -8), new Vector2(54, 24), 17, LightText, false, TextAnchor.MiddleRight),
                Magazine = PlaceLabel("Magazine Ammo", "18", ammo, TopLeft, TopLeft, new Vector2(14, -27), new Vector2(54, 39), 34, LightText, true),
                Reserve = PlaceLabel("Reserve Ammo", "/ 108", ammo, TopLeft, TopLeft, new Vector2(66, -40), new Vector2(97, 25), 15, MutedText),
                HealthFill = healthFill,
                ReloadFill = reloadFill.rectTransform,
                ReloadMeter = reload.gameObject,
                DamageFlash = damage,
                Hit = FillLabel("Status", "Hit", hit, 15, Gold, true, TextAnchor.MiddleCenter),
                Prompt = FillLabel("Hint", "E   Resupply", prompt, 15, LightText, true, TextAnchor.MiddleCenter),
                ExitDistance = FillLabel("Distance", "Extraction", exitMarker, 14, LightText, true, TextAnchor.MiddleCenter)
            };
            hit.gameObject.SetActive(false);
            prompt.gameObject.SetActive(false);
            exitMarker.gameObject.SetActive(false);
            reload.gameObject.SetActive(false);
            return view;
        }

        static FieldDisplay.TitleMenu BuildTitle(RectTransform canvas)
        {
            var root = Overlay("Title Screen", canvas);
            var panel = Panel("Title Panel", root, new Vector2(0, .5f), new Vector2(0, .5f),
                new Vector2(88, 0), new Vector2(360, 0), PanelInk);
            AddStackLayout(panel, 24);
            AddLayoutLabel("Genre", "Zombie survival", panel, 21, 14, Gold, true);
            AddLayoutLabel("Game Title", "LAST\nSTAND", panel, 159, 68, LightText, true);
            AddLayoutLabel("Intro", "Clear the warehouse. Reach the outpost.", panel, 45, 16, MutedText);

            Button play = AddButton("Begin Operation Button", "Begin operation", panel, true, out _);
            Button controlsButton = AddButton("Controls Button", "Controls", panel, false, out _);
            Button quit = AddButton("Quit Button", "Quit game", panel, false, out _);
            var controls = Place("Controls Panel", panel, Center, Center, Vector2.zero, Vector2.zero);
            controls.gameObject.AddComponent<LayoutElement>().preferredHeight = 50;
            FillLabel("Controls Text", "WASD  Move    Mouse  Aim    LMB  Fire\nR  Reload      E  Resupply     Esc  Pause",
                controls, 13, MutedText, false, TextAnchor.MiddleLeft);
            controls.gameObject.SetActive(false);
            return new FieldDisplay.TitleMenu
            {
                Root = root.gameObject,
                ControlsPanel = controls.gameObject,
                Begin = play,
                Controls = controlsButton,
                Quit = quit
            };
        }

        static FieldDisplay.ResultsMenu BuildResults(RectTransform canvas)
        {
            var root = Overlay("Pause and Results", canvas);
            AddImage(root, new Color(.04f, .05f, .04f, .74f));
            var panel = Panel("Results Panel", root, Center, Center, Vector2.zero, new Vector2(395, 0), PanelInk);
            AddStackLayout(panel, 24);
            var view = new FieldDisplay.ResultsMenu
            {
                Root = root.gameObject,
                Location = AddLayoutLabel("Location", "Abandoned Warehouse", panel, 21, 14, Gold, true),
                Heading = AddLayoutLabel("Heading", "Paused", panel, 47, 34, LightText, true),
                Details = AddLayoutLabel("Details", "Esc to resume, or restart this sector.", panel, 35, 16, MutedText)
            };

            view.Primary = AddButton("Primary Action Button", "Resume", panel, true, out var primaryLabel);
            view.PrimaryLabel = primaryLabel;
            view.Restart = AddButton("Restart Sector Button", "Restart sector", panel, false, out _);
            view.MainMenu = AddButton("Main Menu Button", "Main menu", panel, false, out _);
            return view;
        }

        static Image CreateMeter(string name, RectTransform parent, Vector2 position, out RectTransform bar)
        {
            bar = Panel(name, parent, Vector2.zero, Vector2.zero, position, new Vector2(149, 4), new Color(.28f, .28f, .23f));
            var fill = Overlay("Fill", bar);
            return AddImage(fill, Gold);
        }

        static void AddStackLayout(RectTransform panel, int padding)
        {
            var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = 6;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fit = panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var stripe = DrawStretchImage("Accent", panel, TopLeft, TopRight, new Vector2(0, -3), Vector2.zero, Gold);
            stripe.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }

        static Button AddButton(string name, string text, RectTransform parent, bool primary, out Text label)
        {
            var rect = Place(name, parent, Center, Center, Vector2.zero, new Vector2(0, 38));
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 38;
            var image = AddImage(rect, Color.white);
            image.raycastTarget = true;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = primary ? Gold : DarkButton;
            colors.highlightedColor = primary ? new Color(.96f, .85f, .65f) : new Color(.30f, .30f, .23f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = primary ? new Color(.71f, .53f, .32f) : new Color(.25f, .25f, .18f);
            button.colors = colors;

            label = FillLabel("Label", text, rect, 16, primary ? PanelInk : LightText, primary, TextAnchor.MiddleLeft);
            label.rectTransform.offsetMin = new Vector2(12, 0);
            label.rectTransform.offsetMax = new Vector2(-12, 0);
            return button;
        }

        static Text AddLayoutLabel(string name, string text, RectTransform parent, float height, int size, Color color, bool bold = false)
        {
            var rect = Place(name, parent, Center, Center, Vector2.zero, new Vector2(0, height));
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return AddLabel(rect, text, size, color, bold, TextAnchor.MiddleLeft);
        }

        static Text PlaceLabel(string name, string text, RectTransform parent, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size, int fontSize, Color color, bool bold = false, TextAnchor alignment = TextAnchor.MiddleLeft) =>
            AddLabel(Place(name, parent, anchor, pivot, position, size), text, fontSize, color, bold, alignment);

        static Text FillLabel(string name, string text, RectTransform parent, int size, Color color, bool bold, TextAnchor alignment) =>
            AddLabel(Overlay(name, parent), text, size, color, bold, alignment);

        static Text AddLabel(RectTransform rect, string content, int size, Color color, bool bold, TextAnchor alignment)
        {
            var label = rect.gameObject.AddComponent<Text>();
            label.text = content;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            return label;
        }

        static RectTransform Panel(string name, RectTransform parent, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size, Color color) =>
            DrawImage(name, parent, anchor, pivot, position, size, color).rectTransform;

        static Image DrawImage(string name, RectTransform parent, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size, Color color) =>
            AddImage(Place(name, parent, anchor, pivot, position, size), color);

        static Image DrawStretchImage(string name, RectTransform parent, Vector2 min, Vector2 max,
            Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var rect = Place(name, parent, Center, Center, Vector2.zero, Vector2.zero);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return AddImage(rect, color);
        }

        static Image AddImage(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static RectTransform Overlay(string name, RectTransform parent)
        {
            var rect = Place(name, parent, Center, Center, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        static RectTransform Place(string name, RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = 5;
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
