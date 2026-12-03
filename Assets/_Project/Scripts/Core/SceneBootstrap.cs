using System;
using System.Reflection;
using HotelTycoon.AI;
using HotelTycoon.Audio;
using HotelTycoon.Events;
using HotelTycoon.Hotel;
using HotelTycoon.Housekeeping;
using HotelTycoon.Interaction;
using HotelTycoon.Progression;
using HotelTycoon.Staff;
using HotelTycoon.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HotelTycoon.Core
{
    /// <summary>
    /// Builds the complete playable MVP from code: managers, greybox hotel, player,
    /// guest template, spawner waypoints and the whole runtime UI — already wired.
    ///
    /// Two entry points use it, so there is only ONE construction path to maintain:
    ///   • Editor:  Tools > Hotel MVP > Generate Playable Scene (see HotelSceneGenerator).
    ///   • Runtime: drop this component on an empty GameObject in an empty scene and press
    ///              Play; it detects an unbuilt scene and builds everything in Awake.
    ///
    /// This is bootstrap code, not gameplay code: it is the only place that is allowed to
    /// touch private serialized fields (through reflection), because the alternative —
    /// a public setter on every manager — would weaken the encapsulation of the runtime
    /// systems just to support a scene generator. It runs exactly once, so the reflection
    /// cost is irrelevant to frame time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneBootstrap : MonoBehaviour
    {
        [Header("Automatic build")]
        [Tooltip("Build the hotel in Awake when the open scene has no GameManager yet.")]
        [SerializeField] private bool _autoBuildOnAwake = true;

        [Tooltip("Never build on top of a scene that already contains a GameManager.")]
        [SerializeField] private bool _skipWhenSceneIsBuilt = true;

        // ----- Greybox palette -------------------------------------------------
        private static readonly Color FloorColor = new Color(0.20f, 0.21f, 0.23f);
        private static readonly Color WallColor = new Color(0.52f, 0.54f, 0.58f);
        private static readonly Color TrimColor = new Color(0.33f, 0.35f, 0.39f);
        private static readonly Color DeskColor = new Color(0.36f, 0.24f, 0.16f);
        private static readonly Color DoorColor = new Color(0.28f, 0.21f, 0.15f);
        private static readonly Color GuestColor = new Color(0.42f, 0.66f, 0.92f);

        private static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.10f, 0.96f);
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.68f);
        private static readonly Color BarColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color ButtonColor = new Color(0.20f, 0.44f, 0.78f);
        private static readonly Color ButtonQuietColor = new Color(0.24f, 0.25f, 0.29f);
        private static readonly Color TextColor = new Color(0.94f, 0.95f, 0.97f);
        private static readonly Color MutedTextColor = new Color(0.72f, 0.75f, 0.80f);
        private static readonly Color AccentColor = new Color(0.98f, 0.80f, 0.35f);
        private static readonly Color GoodColor = new Color(0.55f, 0.90f, 0.62f);

        // ----- Runtime entry point --------------------------------------------

        private void Awake()
        {
            if (!_autoBuildOnAwake)
            {
                return;
            }

            if (_skipWhenSceneIsBuilt && FindExistingGameManager() != null)
            {
                return;
            }

            Build();
        }

        [ContextMenu("Build Playable Scene")]
        private void BuildFromContextMenu()
        {
            Build();
        }

        // ----- Public API -----------------------------------------------------

        /// <summary>
        /// Creates the managers, hotel, player, guest template and UI, wires every
        /// reference and returns the GameManager root. Returns null when the scene
        /// already contains a GameManager (protects against double construction).
        /// </summary>
        public static GameObject Build()
        {
            GameManager existing = FindExistingGameManager();
            if (existing != null)
            {
                Debug.LogWarning(
                    "[SceneBootstrap] This scene already contains a GameManager; nothing was built. " +
                    "Use File > New Scene (or Tools > Hotel MVP > Generate Playable Scene) for a fresh setup.",
                    existing);
                return null;
            }

            // Order matters. Scene objects are created inactive and only activated once
            // their serialized fields are assigned, so Awake() always sees a wired object.
            GameObject hotelRoot = BuildHotel(out Transform roomsRoot, out Transform spawnPoint,
                out Transform frontDeskPoint, out Transform exitPoint);

            Camera playerCamera = BuildPlayer(out FirstPersonController player,
                out PlayerInteraction interaction);

            BuildUI(player, out HUDManager hud, out FrontDeskUI frontDeskUI, out NightAuditUI nightAuditUI,
                out ManagementUI managementUI);

            GuestAI guestPrefab = BuildGuestTemplate();

            GameObject managerRoot = BuildManagers(roomsRoot, spawnPoint, frontDeskPoint, exitPoint,
                guestPrefab, player, interaction, hud, frontDeskUI, nightAuditUI, managementUI);

            Debug.Log(
                "[SceneBootstrap] Playable hotel built: 4 rooms, player, guest spawner and UI. " +
                "F = front desk, E = interact with a door, WASD + mouse = move.", managerRoot);

            return managerRoot;
        }

        // ----- Hotel greybox --------------------------------------------------

        private static GameObject BuildHotel(
            out Transform roomsRoot,
            out Transform spawnPoint,
            out Transform frontDeskPoint,
            out Transform exitPoint)
        {
            GameObject root = new GameObject("Hotel");
            root.SetActive(false);
            Transform t = root.transform;

            // --- Shell -------------------------------------------------------
            CreateBox("Floor", t, new Vector3(0f, -0.1f, 1f), new Vector3(24f, 0.2f, 22f), FloorColor);

            // Front wall, split so guests can walk in through the entrance gap.
            CreateBox("Wall_Front_L", t, new Vector3(-6.8f, 1.5f, -8f), new Vector3(10.4f, 3f, 0.2f), WallColor);
            CreateBox("Wall_Front_R", t, new Vector3(6.8f, 1.5f, -8f), new Vector3(10.4f, 3f, 0.2f), WallColor);
            CreateBox("Wall_Back", t, new Vector3(0f, 1.5f, 12f), new Vector3(24f, 3f, 0.2f), WallColor);
            CreateBox("Wall_Left", t, new Vector3(-12f, 1.5f, 2f), new Vector3(0.2f, 3f, 20f), WallColor);
            CreateBox("Wall_Right", t, new Vector3(12f, 1.5f, 2f), new Vector3(0.2f, 3f, 20f), WallColor);

            // Divider between lobby and the room wing, with the corridor opening.
            CreateBox("Wall_Divider_L", t, new Vector3(-6.9f, 1.5f, 0f), new Vector3(10.2f, 3f, 0.2f), WallColor);
            CreateBox("Wall_Divider_R", t, new Vector3(6.9f, 1.5f, 0f), new Vector3(10.2f, 3f, 0.2f), WallColor);

            // --- Corridor ----------------------------------------------------
            // Three segments per side leave two door openings (z 1.2-2.4 and 4.6-5.8).
            CreateCorridorSide(t, -1.8f, "L");
            CreateCorridorSide(t, 1.8f, "R");
            // The corridor end wall leaves a central opening into the floor 2 wing.
            CreateBox("Wall_CorridorEnd_L", t, new Vector3(-2.2f, 1.5f, 7f), new Vector3(1.6f, 3f, 0.2f), WallColor);
            CreateBox("Wall_CorridorEnd_R", t, new Vector3(2.2f, 1.5f, 7f), new Vector3(1.6f, 3f, 0.2f), WallColor);

            // --- Room shells -------------------------------------------------
            CreateBox("Wall_RoomsLeftOuter", t, new Vector3(-8f, 1.5f, 3.5f), new Vector3(0.2f, 3f, 7f), WallColor);
            CreateBox("Wall_RoomsRightOuter", t, new Vector3(8f, 1.5f, 3.5f), new Vector3(0.2f, 3f, 7f), WallColor);
            CreateBox("Wall_RoomsLeftSplit", t, new Vector3(-4.9f, 1.5f, 3.5f), new Vector3(6.2f, 3f, 0.2f), WallColor);
            CreateBox("Wall_RoomsRightSplit", t, new Vector3(4.9f, 1.5f, 3.5f), new Vector3(6.2f, 3f, 0.2f), WallColor);
            CreateBox("Wall_RoomsLeftEnd", t, new Vector3(-4.9f, 1.5f, 7f), new Vector3(6.2f, 3f, 0.2f), WallColor);
            CreateBox("Wall_RoomsRightEnd", t, new Vector3(4.9f, 1.5f, 7f), new Vector3(6.2f, 3f, 0.2f), WallColor);

            // --- Reception ---------------------------------------------------
            CreateBox("ReceptionDesk", t, new Vector3(0f, 0.55f, -3.2f), new Vector3(4f, 1.1f, 0.9f), DeskColor);
            CreateBox("ReceptionCounter", t, new Vector3(0f, 1.18f, -3.2f), new Vector3(4.2f, 0.08f, 1.05f), TrimColor);
            CreateBox("ReceptionBackboard", t, new Vector3(0f, 1.6f, -4.9f), new Vector3(6f, 2.4f, 0.15f), TrimColor);

            // --- Room doors --------------------------------------------------
            GameObject rooms = new GameObject("Rooms");
            rooms.transform.SetParent(t, false);
            roomsRoot = rooms.transform;

            CreateRoom(roomsRoot, "Room_101", "101", RoomType.Single, 1, 89f, 1, -1.8f, 1.8f);
            CreateRoom(roomsRoot, "Room_102", "102", RoomType.Double, 2, 135f, 1, -1.8f, 5.2f);
            CreateRoom(roomsRoot, "Room_201", "201", RoomType.Double, 2, 149f, 2, 1.8f, 1.8f);
            CreateRoom(roomsRoot, "Room_202", "202", RoomType.Suite, 4, 249f, 2, 1.8f, 5.2f);

            // --- Floor 2 expansion wing -------------------------------------
            // Built locked (isEnabled = false) and opened by the Floor 2 expansion, so
            // occupancy, RevPAR and housekeeping see 8 rooms only once it is bought.
            CreateBox("Wall_ExpansionBack", t, new Vector3(0f, 1.5f, 10.6f), new Vector3(8.4f, 3f, 0.2f), WallColor);
            CreateBox("Wall_ExpansionSide_L", t, new Vector3(-4.1f, 1.5f, 8.8f), new Vector3(0.2f, 3f, 3.6f), WallColor);
            CreateBox("Wall_ExpansionSide_R", t, new Vector3(4.1f, 1.5f, 8.8f), new Vector3(0.2f, 3f, 3.6f), WallColor);

            CreateRoom(roomsRoot, "Room_301", "301", RoomType.Double, 2, 149f, 2, -3f, 9.6f, true);
            CreateRoom(roomsRoot, "Room_302", "302", RoomType.Double, 2, 149f, 2, -1f, 9.6f, true);
            CreateRoom(roomsRoot, "Room_303", "303", RoomType.Suite, 4, 249f, 2, 1f, 9.6f, true);
            CreateRoom(roomsRoot, "Room_304", "304", RoomType.Suite, 4, 349f, 2, 3f, 9.6f, true);

            // --- Waypoints for the guest spawner -----------------------------
            spawnPoint = CreateMarker("SpawnPoint", t, new Vector3(0f, 0f, -8.8f));
            frontDeskPoint = CreateMarker("FrontDeskPoint", t, new Vector3(0f, 0f, -2.1f));
            exitPoint = CreateMarker("ExitPoint", t, new Vector3(0f, 0f, -9.4f));

            // --- Light -------------------------------------------------------
            GameObject lightGo = new GameObject("Directional Light");
            lightGo.transform.SetParent(t, false);
            lightGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;

            root.SetActive(true);
            return root;
        }

        private static void CreateCorridorSide(Transform parent, float x, string suffix)
        {
            CreateBox("Wall_Corridor" + suffix + "_1", parent, new Vector3(x, 1.5f, 0.6f), new Vector3(0.2f, 3f, 1.2f), WallColor);
            CreateBox("Wall_Corridor" + suffix + "_2", parent, new Vector3(x, 1.5f, 3.5f), new Vector3(0.2f, 3f, 2.2f), WallColor);
            CreateBox("Wall_Corridor" + suffix + "_3", parent, new Vector3(x, 1.5f, 6.4f), new Vector3(0.2f, 3f, 1.2f), WallColor);
        }

        /// <summary>
        /// One room = a door body carrying the RoomController, a status light above it and
        /// an anchor guests walk to. The door's BoxCollider makes the room reachable by the
        /// player's interaction raycast with no extra setup.
        /// </summary>
        private static void CreateRoom(
            Transform parent,
            string name,
            string roomNumber,
            RoomType type,
            int maxOccupancy,
            float nightlyRate,
            int floor,
            float x,
            float z,
            bool expansion = false)
        {
            GameObject door = GameObject.CreatePrimitive(PrimitiveType.Cube);
            door.name = name;
            door.transform.SetParent(parent, false);
            door.transform.position = new Vector3(x, 1.05f, z);
            door.transform.localScale = new Vector3(0.16f, 2.1f, 1.15f);
            Tint(door, DoorColor);

            // The status light and the guest anchor are siblings, not children: the door is
            // scaled non-uniformly, so parenting them would distort their size and offsets.
            GameObject status = GameObject.CreatePrimitive(PrimitiveType.Cube);
            status.name = name + "_StatusLight";
            status.transform.SetParent(parent, false);
            status.transform.position = new Vector3(x, 2.4f, z);
            status.transform.localScale = new Vector3(0.3f, 0.22f, 0.9f);

            float corridorSide = x < 0f ? 1f : -1f;
            GameObject anchor = new GameObject(name + "_GuestAnchor");
            anchor.transform.SetParent(parent, false);
            anchor.transform.position = new Vector3(x + corridorSide * 0.9f, 0f, z);

            RoomController room = door.AddComponent<RoomController>();

            room.Data.roomId = "room_" + roomNumber;
            room.Data.roomNumber = roomNumber;

            // Floor matters for gameplay: VIPs who ask for a high floor judge this value.
            room.Data.floor = floor;
            room.Data.roomType = type;
            room.Data.maxOccupancy = maxOccupancy;
            room.Data.nightlyRate = nightlyRate;
            room.Data.isExpansionWing = expansion;
            room.Data.isEnabled = !expansion;

            SetField(room, "_statusRenderers", new Renderer[] { status.GetComponent<Renderer>() });
            SetField(room, "_interactionAnchor", anchor.transform);
        }

        private static Transform CreateMarker(string name, Transform parent, Vector3 position)
        {
            GameObject marker = new GameObject(name);
            marker.transform.SetParent(parent, false);
            marker.transform.position = position;
            return marker.transform;
        }

        // ----- Player ---------------------------------------------------------

        private static Camera BuildPlayer(out FirstPersonController player, out PlayerInteraction interaction)
        {
            GameObject playerGo = new GameObject("Player");
            playerGo.transform.position = new Vector3(2.6f, 0.1f, -5.2f);
            playerGo.transform.rotation = Quaternion.Euler(0f, -45f, 0f);

            CharacterController controller = playerGo.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.35f;
            controller.slopeLimit = 50f;

            GameObject pivot = new GameObject("CameraPivot");
            pivot.tag = "MainCamera";
            pivot.transform.SetParent(playerGo.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 1.62f, 0f);

            Camera camera = pivot.AddComponent<Camera>();
            camera.fieldOfView = 68f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 200f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.06f, 0.08f);

            pivot.AddComponent<AudioListener>();

            player = playerGo.AddComponent<FirstPersonController>();
            interaction = playerGo.AddComponent<PlayerInteraction>();

            SetField(player, "_cameraPivot", pivot.transform);
            SetField(interaction, "_camera", camera);

            return camera;
        }

        // ----- Guest template -------------------------------------------------

        /// <summary>
        /// GuestSpawner instantiates a prefab reference. In a generated scene there is no
        /// prefab asset, so a live template object is used instead. It sits far below the
        /// map where nothing can see or hit it; GetComponentInChildren keeps it self-contained.
        /// </summary>
        private static GuestAI BuildGuestTemplate()
        {
            GameObject template = new GameObject("GuestTemplate (spawner source)");
            template.transform.position = new Vector3(0f, -200f, 0f);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(template.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            Tint(body, GuestColor);

            // Guests are visual only: removing the collider stops them pushing the player
            // around or blocking the interaction raycast while they queue at the desk.
            Collider bodyCollider = body.GetComponent<Collider>();
            SafeDestroy(bodyCollider);

            GuestAI guest = template.AddComponent<GuestAI>();
            SetField(guest, "_moveSpeed", 1.8f);
            return guest;
        }

        // ----- Managers -------------------------------------------------------

        private static GameObject BuildManagers(
            Transform roomsRoot,
            Transform spawnPoint,
            Transform frontDeskPoint,
            Transform exitPoint,
            GuestAI guestPrefab,
            FirstPersonController player,
            PlayerInteraction interaction,
            HUDManager hud,
            FrontDeskUI frontDeskUI,
            NightAuditUI nightAuditUI,
            ManagementUI managementUI)
        {
            GameObject root = new GameObject("GameManager");
            root.SetActive(false);

            TimeManager time = root.AddComponent<TimeManager>();
            EconomyManager economy = root.AddComponent<EconomyManager>();
            SaveLoadManager saveLoad = root.AddComponent<SaveLoadManager>();
            LocalizationManager localization = root.AddComponent<LocalizationManager>();
            HotelManager hotel = root.AddComponent<HotelManager>();
            HousekeepingManager housekeeping = root.AddComponent<HousekeepingManager>();
            GuestSpawner spawner = root.AddComponent<GuestSpawner>();
            StaffManager staff = root.AddComponent<StaffManager>();
            UpgradeManager upgrades = root.AddComponent<UpgradeManager>();
            PricingManager pricing = root.AddComponent<PricingManager>();
            EventManager events = root.AddComponent<EventManager>();
            MilestoneManager milestones = root.AddComponent<MilestoneManager>();
            AudioManager audio = root.AddComponent<AudioManager>();
            GameManager gameManager = root.AddComponent<GameManager>();

            SetField(hotel, "_roomsRoot", roomsRoot);
            SetField(spawner, "_guestPrefab", guestPrefab);
            SetField(spawner, "_spawnPoint", spawnPoint);
            SetField(spawner, "_frontDeskPoint", frontDeskPoint);
            SetField(spawner, "_exitPoint", exitPoint);

            SetField(gameManager, "_time", time);
            SetField(gameManager, "_economy", economy);
            SetField(gameManager, "_saveLoad", saveLoad);
            SetField(gameManager, "_localization", localization);
            SetField(gameManager, "_hotel", hotel);
            SetField(gameManager, "_housekeeping", housekeeping);
            SetField(gameManager, "_spawner", spawner);
            SetField(gameManager, "_staff", staff);
            SetField(gameManager, "_upgrades", upgrades);
            SetField(gameManager, "_pricing", pricing);
            SetField(gameManager, "_events", events);
            SetField(gameManager, "_milestones", milestones);
            SetField(gameManager, "_audio", audio);
            SetField(gameManager, "_managementUI", managementUI);
            SetField(gameManager, "_playerInteraction", interaction);
            SetField(gameManager, "_hud", hud);
            SetField(gameManager, "_frontDeskUI", frontDeskUI);
            SetField(gameManager, "_nightAuditUI", nightAuditUI);

            // Safe new-game default: never resurrect a save from another scene while the
            // player is testing. Designer can tick "Load Save On Start" if they want it.
            SetField(gameManager, "_loadSaveOnStart", false);
            SetField(gameManager, "_autoSaveOnQuit", true);

            // Everything is wired, so Awake() can now run on the managers.
            root.SetActive(true);
            return root;
        }

        // ----- UI -------------------------------------------------------------

        private static void BuildUI(
            FirstPersonController player,
            out HUDManager hud,
            out FrontDeskUI frontDeskUI,
            out NightAuditUI nightAuditUI,
            out ManagementUI managementUI)
        {
            GameObject eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<StandaloneInputModule>();

            GameObject canvasGo = new GameObject("UI Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            Transform canvasRoot = canvasGo.transform;

            // --- Persistent controllers (must stay active while panels are hidden) ---
            RectTransform controllers = CreateRect("UI Controllers", canvasRoot,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // --- HUD ---------------------------------------------------------
            RectTransform hudRoot = CreateRect("HUD", canvasRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            hud = hudRoot.gameObject.AddComponent<HUDManager>();

            Image bar = CreateImage("TopBar", hudRoot, BarColor,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -64f), Vector2.zero);

            TMP_Text dayText = CreateText(bar.transform, "DayText", "Day 1", 24f,
                TextAlignmentOptions.Left, TextColor, AnchorLeft(), AnchorLeft(), new Vector2(24f, -16f), new Vector2(164f, 16f));
            TMP_Text clockText = CreateText(bar.transform, "ClockText", "08:00", 24f,
                TextAlignmentOptions.Left, AccentColor, AnchorLeft(), AnchorLeft(), new Vector2(176f, -16f), new Vector2(336f, 16f));
            TMP_Text moneyText = CreateText(bar.transform, "MoneyText", "Balance $0.00", 24f,
                TextAlignmentOptions.Left, GoodColor, AnchorLeft(), AnchorLeft(), new Vector2(348f, -16f), new Vector2(620f, 16f));
            TMP_Text occupancyText = CreateText(bar.transform, "OccupancyText", "Rooms 0/0", 22f,
                TextAlignmentOptions.Left, TextColor, AnchorLeft(), AnchorLeft(), new Vector2(640f, -16f), new Vector2(1040f, 16f));
            TMP_Text housekeepingText = CreateText(bar.transform, "HousekeepingText", "Housekeeping queue: 0", 22f,
                TextAlignmentOptions.Left, TextColor, AnchorLeft(), AnchorLeft(), new Vector2(1000f, -16f), new Vector2(1330f, 16f));
            TMP_Text starsText = CreateText(bar.transform, "StarsText", "Hotel 3.0/5 ★", 22f,
                TextAlignmentOptions.Left, AccentColor, AnchorLeft(), AnchorLeft(), new Vector2(1340f, -16f), new Vector2(1640f, 16f));
            TMP_Text speedText = CreateText(bar.transform, "SpeedText", "Speed: Normal", 22f,
                TextAlignmentOptions.Right, MutedTextColor, AnchorRight(), AnchorRight(), new Vector2(-260f, -16f), new Vector2(-24f, 16f));

            // Phase 3: opens the management screen (upgrades, staff, floor 2).
            Button manageButton = CreateButton(bar.transform, "ManageButton", "Manage", ButtonColor,
                AnchorRight(), AnchorRight(), new Vector2(-420f, -54f), new Vector2(-272f, -10f), 18f);

            TMP_Text promptText = CreateText(hudRoot, "PromptText", string.Empty, 28f,
                TextAlignmentOptions.Center, AccentColor, AnchorBottomCenter(), AnchorBottomCenter(),
                new Vector2(-520f, 148f), new Vector2(520f, 192f));

            TMP_Text notificationText = CreateText(hudRoot, "NotificationText", string.Empty, 25f,
                TextAlignmentOptions.Center, TextColor, AnchorTopCenter(), AnchorTopCenter(),
                new Vector2(-560f, -128f), new Vector2(560f, -84f));

            SetField(hud, "_dayText", dayText);
            SetField(hud, "_clockText", clockText);
            SetField(hud, "_moneyText", moneyText);
            SetField(hud, "_occupancyText", occupancyText);
            SetField(hud, "_housekeepingText", housekeepingText);
            SetField(hud, "_starsText", starsText);
            SetField(hud, "_speedText", speedText);
            SetField(hud, "_promptText", promptText);
            SetField(hud, "_notificationText", notificationText);

            // --- Phase 4 random event banner ------------------------------------
            Image eventBanner = CreateImage("EventBanner", hudRoot, PanelColor,
                AnchorTopCenter(), AnchorTopCenter(), new Vector2(-560f, -330f), new Vector2(560f, -196f));

            TMP_Text eventText = CreateText(eventBanner.transform, "EventText", string.Empty, 21f,
                TextAlignmentOptions.Center, AccentColor, AnchorTopLeft(), AnchorTopRight(),
                new Vector2(16f, -124f), new Vector2(-16f, -8f));

            Button eventChoiceFirst = CreateButton(eventBanner.transform, "EventChoiceFirstButton", "Got it", ButtonColor,
                AnchorBottomLeft(), AnchorBottomCenter(), new Vector2(16f, 8f), new Vector2(-6f, 52f), 18f);
            Button eventChoiceSecond = CreateButton(eventBanner.transform, "EventChoiceSecondButton", "Ignore it", ButtonQuietColor,
                AnchorBottomCenter(), AnchorBottomRight(), new Vector2(6f, 8f), new Vector2(-16f, 52f), 18f);

            SetField(hud, "_eventPanel", eventBanner.gameObject);
            SetField(hud, "_eventText", eventText);
            SetField(hud, "_eventChoiceButtons", new[] { eventChoiceFirst, eventChoiceSecond });
            eventBanner.gameObject.SetActive(false);

            // --- Front desk ---------------------------------------------------
            RectTransform deskPanel = CreateRect("FrontDeskPanel", canvasRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image deskDim = deskPanel.gameObject.AddComponent<Image>();
            deskDim.color = DimColor;
            deskDim.raycastTarget = true;

            Image deskWindow = CreateImage("Window", deskPanel, PanelColor,
                AnchorCenter(), AnchorCenter(), new Vector2(-480f, -360f), new Vector2(480f, 360f));

            TMP_Text deskTitle = CreateText(deskWindow.transform, "Title", "Front Desk", 36f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(28f, -74f), new Vector2(600f, -22f));
            TMP_Text deskWaiting = CreateText(deskWindow.transform, "WaitingCount", "Waiting: 0", 22f,
                TextAlignmentOptions.Right, MutedTextColor, AnchorTopRight(), AnchorTopRight(), new Vector2(-300f, -66f), new Vector2(-28f, -28f));

            TMP_Text deskGuest = CreateText(deskWindow.transform, "GuestText", string.Empty, 21f,
                TextAlignmentOptions.TopLeft, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(28f, -224f), new Vector2(460f, -108f));
            TMP_Text deskRoom = CreateText(deskWindow.transform, "RoomText", string.Empty, 21f,
                TextAlignmentOptions.TopLeft, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(500f, -224f), new Vector2(932f, -108f));

            Button guestPrev = CreateButton(deskWindow.transform, "PrevGuestButton", "◀ Guest", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(28f, -278f), new Vector2(152f, -234f), 20f);
            Button guestNext = CreateButton(deskWindow.transform, "NextGuestButton", "Guest ▶", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(162f, -278f), new Vector2(286f, -234f), 20f);
            Button roomPrev = CreateButton(deskWindow.transform, "PrevRoomButton", "◀ Room", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(500f, -278f), new Vector2(624f, -234f), 20f);
            Button roomNext = CreateButton(deskWindow.transform, "NextRoomButton", "Room ▶", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(634f, -278f), new Vector2(758f, -234f), 20f);

            TMP_Text deskStatus = CreateText(deskWindow.transform, "StatusText", string.Empty, 21f,
                TextAlignmentOptions.Center, GoodColor, AnchorBottomLeft(), AnchorBottomRight(),
                new Vector2(28f, 18f), new Vector2(-28f, 56f));
            TMP_Text deskHint = CreateText(deskWindow.transform, "HintText", string.Empty, 18f,
                TextAlignmentOptions.Center, MutedTextColor, AnchorBottomLeft(), AnchorBottomRight(),
                new Vector2(28f, 66f), new Vector2(-28f, 98f));

            Button checkInButton = CreateButton(deskWindow.transform, "CheckInButton", "Check in", ButtonColor,
                AnchorBottomRight(), AnchorBottomRight(), new Vector2(-330f, 108f), new Vector2(-28f, 168f), 24f);
            Button closeButton = CreateButton(deskWindow.transform, "CloseButton", "Close", ButtonQuietColor,
                AnchorBottomLeft(), AnchorBottomLeft(), new Vector2(28f, 108f), new Vector2(178f, 168f), 24f);

            // --- Phase 2 front desk controls ----------------------------------
            // Blacklist the selected guest, inspect the selected room, and return a
            // lost item. Lost & found has its own list because it is not per-room.
            Button blacklistButton = CreateButton(deskWindow.transform, "BlacklistButton", "Blacklist", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(28f, -346f), new Vector2(198f, -302f), 20f);
            Button returnItemButton = CreateButton(deskWindow.transform, "ReturnLostItemButton", "Return", ButtonQuietColor,
                AnchorTopRight(), AnchorTopRight(), new Vector2(-300f, -346f), new Vector2(-28f, -302f), 20f);
            Button inspectButton = CreateButton(deskWindow.transform, "InspectButton", "Inspect room", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(28f, -392f), new Vector2(198f, -348f), 20f);

            TMP_Text deskLostFound = CreateText(deskWindow.transform, "LostFoundText", string.Empty, 19f,
                TextAlignmentOptions.TopLeft, MutedTextColor, AnchorTopLeft(), AnchorTopLeft(),
                new Vector2(210f, -474f), new Vector2(740f, -352f));

            frontDeskUI = controllers.gameObject.AddComponent<FrontDeskUI>();
            SetField(frontDeskUI, "_panel", deskPanel.gameObject);
            SetField(frontDeskUI, "_player", player);
            SetField(frontDeskUI, "_titleText", deskTitle);
            SetField(frontDeskUI, "_waitingCountText", deskWaiting);
            SetField(frontDeskUI, "_guestText", deskGuest);
            SetField(frontDeskUI, "_roomText", deskRoom);
            SetField(frontDeskUI, "_statusText", deskStatus);
            SetField(frontDeskUI, "_hintText", deskHint);
            SetField(frontDeskUI, "_prevGuestButton", guestPrev);
            SetField(frontDeskUI, "_nextGuestButton", guestNext);
            SetField(frontDeskUI, "_prevRoomButton", roomPrev);
            SetField(frontDeskUI, "_nextRoomButton", roomNext);
            SetField(frontDeskUI, "_checkInButton", checkInButton);
            SetField(frontDeskUI, "_closeButton", closeButton);
            SetField(frontDeskUI, "_lostFoundText", deskLostFound);
            SetField(frontDeskUI, "_blacklistButton", blacklistButton);
            SetField(frontDeskUI, "_returnLostItemButton", returnItemButton);
            SetField(frontDeskUI, "_inspectButton", inspectButton);
            deskPanel.gameObject.SetActive(false);

            // --- Night audit ---------------------------------------------------
            RectTransform auditPanel = CreateRect("NightAuditPanel", canvasRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image auditDim = auditPanel.gameObject.AddComponent<Image>();
            auditDim.color = DimColor;
            auditDim.raycastTarget = true;

            Image auditWindow = CreateImage("Window", auditPanel, PanelColor,
                AnchorCenter(), AnchorCenter(), new Vector2(-420f, -380f), new Vector2(420f, 380f));

            TMP_Text auditTitle = CreateText(auditWindow.transform, "Title", "Night audit", 34f,
                TextAlignmentOptions.Left, AccentColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -72f), new Vector2(700f, -22f));

            // Left column: occupancy, the night's gross figures and the operating costs.
            TMP_Text auditOccupancy = CreateText(auditWindow.transform, "OccupancyText", string.Empty, 22f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -120f), new Vector2(390f, -88f));
            TMP_Text auditSellable = CreateText(auditWindow.transform, "SellableText", string.Empty, 19f,
                TextAlignmentOptions.Left, MutedTextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -156f), new Vector2(390f, -124f));
            TMP_Text auditRoomNights = CreateText(auditWindow.transform, "RoomNightsText", string.Empty, 22f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -192f), new Vector2(390f, -160f));
            TMP_Text auditGuests = CreateText(auditWindow.transform, "GuestsText", string.Empty, 22f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -228f), new Vector2(390f, -196f));
            TMP_Text auditRevenue = CreateText(auditWindow.transform, "RevenueText", string.Empty, 22f,
                TextAlignmentOptions.Left, GoodColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -264f), new Vector2(390f, -232f));
            TMP_Text auditExtras = CreateText(auditWindow.transform, "ExtrasText", string.Empty, 22f,
                TextAlignmentOptions.Left, GoodColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -300f), new Vector2(390f, -268f));
            TMP_Text auditPayroll = CreateText(auditWindow.transform, "PayrollText", string.Empty, 22f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -336f), new Vector2(390f, -304f));
            TMP_Text auditUtilities = CreateText(auditWindow.transform, "UtilitiesText", string.Empty, 22f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -372f), new Vector2(390f, -340f));

            // Right column: the PMS KPIs and the net P&L.
            TMP_Text auditAdr = CreateText(auditWindow.transform, "AdrText", string.Empty, 22f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(420f, -120f), new Vector2(810f, -88f));
            TMP_Text auditRevPar = CreateText(auditWindow.transform, "RevParText", string.Empty, 22f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(420f, -156f), new Vector2(810f, -124f));
            TMP_Text auditCommission = CreateText(auditWindow.transform, "CommissionText", string.Empty, 22f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(420f, -192f), new Vector2(810f, -160f));
            TMP_Text auditMaintenance = CreateText(auditWindow.transform, "MaintenanceText", string.Empty, 22f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(420f, -228f), new Vector2(810f, -196f));
            TMP_Text auditNetProfit = CreateText(auditWindow.transform, "NetProfitText", string.Empty, 24f,
                TextAlignmentOptions.Left, AccentColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(420f, -284f), new Vector2(810f, -246f));

            TMP_Text auditHint = CreateText(auditWindow.transform, "HintText", string.Empty, 18f,
                TextAlignmentOptions.Center, MutedTextColor, AnchorBottomLeft(), AnchorBottomRight(),
                new Vector2(30f, 100f), new Vector2(-30f, 148f));

            Button approveButton = CreateButton(auditWindow.transform, "ApproveButton", "Start new day", ButtonColor,
                AnchorBottomRight(), AnchorBottomRight(), new Vector2(-300f, 28f), new Vector2(-30f, 86f), 24f);

            nightAuditUI = controllers.gameObject.AddComponent<NightAuditUI>();
            SetField(nightAuditUI, "_panel", auditPanel.gameObject);
            SetField(nightAuditUI, "_titleText", auditTitle);
            SetField(nightAuditUI, "_occupancyText", auditOccupancy);
            SetField(nightAuditUI, "_roomNightsText", auditRoomNights);
            SetField(nightAuditUI, "_revenueText", auditRevenue);
            SetField(nightAuditUI, "_guestsText", auditGuests);
            SetField(nightAuditUI, "_sellableText", auditSellable);
            SetField(nightAuditUI, "_adrText", auditAdr);
            SetField(nightAuditUI, "_revParText", auditRevPar);
            SetField(nightAuditUI, "_extrasText", auditExtras);
            SetField(nightAuditUI, "_commissionText", auditCommission);
            SetField(nightAuditUI, "_maintenanceText", auditMaintenance);
            SetField(nightAuditUI, "_payrollText", auditPayroll);
            SetField(nightAuditUI, "_utilitiesText", auditUtilities);
            SetField(nightAuditUI, "_netProfitText", auditNetProfit);
            SetField(nightAuditUI, "_hintText", auditHint);
            SetField(nightAuditUI, "_approveButton", approveButton);
            auditPanel.gameObject.SetActive(false);

            // --- Management (Phase 3) ------------------------------------------
            // Room upgrades, staff hire/fire and the floor 2 expansion. The panel is a
            // view: every button calls UpgradeManager or StaffManager.
            RectTransform managePanel = CreateRect("ManagementPanel", canvasRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image manageDim = managePanel.gameObject.AddComponent<Image>();
            manageDim.color = DimColor;
            manageDim.raycastTarget = true;

            Image manageWindow = CreateImage("Window", managePanel, PanelColor,
                AnchorCenter(), AnchorCenter(), new Vector2(-470f, -460f), new Vector2(470f, 460f));

            TMP_Text manageTitle = CreateText(manageWindow.transform, "Title", "Hotel management", 34f,
                TextAlignmentOptions.Left, AccentColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -72f), new Vector2(600f, -22f));
            TMP_Text manageBalance = CreateText(manageWindow.transform, "BalanceText", string.Empty, 22f,
                TextAlignmentOptions.Right, GoodColor, AnchorTopRight(), AnchorTopRight(), new Vector2(-380f, -66f), new Vector2(-30f, -28f));

            // --- Room upgrades
            TMP_Text manageRoom = CreateText(manageWindow.transform, "RoomText", string.Empty, 22f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -132f), new Vector2(600f, -98f));
            Button manageRoomPrev = CreateButton(manageWindow.transform, "PrevRoomButton", "◀ Room", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -190f), new Vector2(170f, -146f), 20f);
            Button manageRoomNext = CreateButton(manageWindow.transform, "NextRoomButton", "Room ▶", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(180f, -190f), new Vector2(320f, -146f), 20f);

            Button upgradeSmartTv = CreateButton(manageWindow.transform, "UpgradeSmartTvButton", "Smart TV", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -240f), new Vector2(430f, -196f), 19f);
            Button upgradePremiumBed = CreateButton(manageWindow.transform, "UpgradePremiumBedButton", "Premium bed", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(460f, -240f), new Vector2(860f, -196f), 19f);
            Button upgradeLuxuryAc = CreateButton(manageWindow.transform, "UpgradeLuxuryAcButton", "Luxury AC", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -292f), new Vector2(430f, -248f), 19f);
            Button upgradeDecor = CreateButton(manageWindow.transform, "UpgradeDecorButton", "Decor package", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(460f, -292f), new Vector2(860f, -248f), 19f);

            // --- Staff
            TMP_Text manageStaff = CreateText(manageWindow.transform, "StaffText", string.Empty, 21f,
                TextAlignmentOptions.Left, MutedTextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -350f), new Vector2(600f, -316f));

            Button hireHousekeeper = CreateButton(manageWindow.transform, "HireHousekeeperButton", "Housekeeper", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -404f), new Vector2(300f, -358f), 18f);
            Button hireReceptionist = CreateButton(manageWindow.transform, "HireReceptionistButton", "Receptionist", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(310f, -404f), new Vector2(580f, -358f), 18f);
            Button hireTechnician = CreateButton(manageWindow.transform, "HireTechnicianButton", "Maintenance tech", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(590f, -404f), new Vector2(860f, -358f), 18f);

            // --- Floor 2 expansion
            TMP_Text manageFloor = CreateText(manageWindow.transform, "FloorText", string.Empty, 20f,
                TextAlignmentOptions.Left, MutedTextColor, AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -452f), new Vector2(760f, -418f));
            Button unlockFloorTwo = CreateButton(manageWindow.transform, "UnlockFloorButton", "Unlock floor 2", ButtonColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -510f), new Vector2(430f, -462f), 20f);

            // --- Phase 4 dynamic pricing --------------------------------------
            TMP_Text managePricing = CreateText(manageWindow.transform, "PricingText", string.Empty, 20f,
                TextAlignmentOptions.Left, TextColor, AnchorTopLeft(), AnchorTopLeft(),
                new Vector2(30f, -566f), new Vector2(760f, -522f));

            Button priceMinus20 = CreateButton(manageWindow.transform, "PriceMinus20Button", "-20%", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(30f, -626f), new Vector2(196f, -580f), 18f);
            Button priceMinus10 = CreateButton(manageWindow.transform, "PriceMinus10Button", "-10%", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(206f, -626f), new Vector2(372f, -580f), 18f);
            Button priceBase = CreateButton(manageWindow.transform, "PriceBaseButton", "0%", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(382f, -626f), new Vector2(548f, -580f), 18f);
            Button pricePlus10 = CreateButton(manageWindow.transform, "PricePlus10Button", "+10%", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(558f, -626f), new Vector2(724f, -580f), 18f);
            Button pricePlus20 = CreateButton(manageWindow.transform, "PricePlus20Button", "+20%", ButtonQuietColor,
                AnchorTopLeft(), AnchorTopLeft(), new Vector2(734f, -626f), new Vector2(900f, -580f), 18f);

            // --- Phase 4 milestone ladder -------------------------------------
            TMP_Text manageMilestones = CreateText(manageWindow.transform, "MilestoneText", string.Empty, 15f,
                TextAlignmentOptions.TopLeft, MutedTextColor, AnchorTopLeft(), AnchorTopLeft(),
                new Vector2(30f, -770f), new Vector2(900f, -642f));

            Button manageMute = CreateButton(manageWindow.transform, "MuteButton", "Mute audio", ButtonQuietColor,
                AnchorBottomLeft(), AnchorBottomLeft(), new Vector2(30f, 24f), new Vector2(230f, 82f), 18f);

            TMP_Text manageStatus = CreateText(manageWindow.transform, "StatusText", string.Empty, 20f,
                TextAlignmentOptions.Center, GoodColor, AnchorBottomLeft(), AnchorBottomRight(),
                new Vector2(30f, 148f), new Vector2(-30f, 194f));
            TMP_Text manageHint = CreateText(manageWindow.transform, "HintText", string.Empty, 17f,
                TextAlignmentOptions.Center, MutedTextColor, AnchorBottomLeft(), AnchorBottomRight(),
                new Vector2(30f, 96f), new Vector2(-30f, 136f));
            Button manageClose = CreateButton(manageWindow.transform, "CloseButton", "Close", ButtonQuietColor,
                AnchorBottomRight(), AnchorBottomRight(), new Vector2(-230f, 24f), new Vector2(-30f, 82f), 22f);

            managementUI = controllers.gameObject.AddComponent<ManagementUI>();
            SetField(managementUI, "_panel", managePanel.gameObject);
            SetField(managementUI, "_player", player);
            SetField(managementUI, "_titleText", manageTitle);
            SetField(managementUI, "_balanceText", manageBalance);
            SetField(managementUI, "_roomText", manageRoom);
            SetField(managementUI, "_staffText", manageStaff);
            SetField(managementUI, "_floorText", manageFloor);
            SetField(managementUI, "_statusText", manageStatus);
            SetField(managementUI, "_hintText", manageHint);
            SetField(managementUI, "_openButton", manageButton);
            SetField(managementUI, "_closeButton", manageClose);
            SetField(managementUI, "_prevRoomButton", manageRoomPrev);
            SetField(managementUI, "_nextRoomButton", manageRoomNext);
            SetField(managementUI, "_floorButton", unlockFloorTwo);
            SetField(managementUI, "_pricingText", managePricing);
            SetField(managementUI, "_milestoneText", manageMilestones);
            SetField(managementUI, "_muteButton", manageMute);
            SetField(managementUI, "_priceButtons", new[] { priceMinus20, priceMinus10, priceBase, pricePlus10, pricePlus20 });
            SetField(managementUI, "_upgradeButtons", new[] { upgradeSmartTv, upgradePremiumBed, upgradeLuxuryAc, upgradeDecor });
            SetField(managementUI, "_hireButtons", new[] { hireHousekeeper, hireReceptionist, hireTechnician });
            managePanel.gameObject.SetActive(false);
        }

        // ----- UI helpers -----------------------------------------------------

        private static Vector2 AnchorLeft() => new Vector2(0f, 0.5f);

        private static Vector2 AnchorRight() => new Vector2(1f, 0.5f);

        private static Vector2 AnchorCenter() => new Vector2(0.5f, 0.5f);

        private static Vector2 AnchorTopLeft() => new Vector2(0f, 1f);

        private static Vector2 AnchorTopRight() => new Vector2(1f, 1f);

        private static Vector2 AnchorTopCenter() => new Vector2(0.5f, 1f);

        private static Vector2 AnchorBottomCenter() => new Vector2(0.5f, 0f);

        private static Vector2 AnchorBottomLeft() => new Vector2(0f, 0f);

        private static Vector2 AnchorBottomRight() => new Vector2(1f, 0f);

        private static RectTransform CreateRect(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        private static Image CreateImage(
            string name,
            Transform parent,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text CreateText(
            Transform parent,
            string name,
            string initialText,
            float fontSize,
            TextAlignmentOptions alignment,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = initialText;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Color background,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            float fontSize)
        {
            Image image = CreateImage(name, parent, background, anchorMin, anchorMax, offsetMin, offsetMax);
            image.raycastTarget = true;

            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            TMP_Text text = CreateText(image.transform, "Label", label, fontSize,
                TextAlignmentOptions.Center, TextColor, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            text.raycastTarget = false;

            return button;
        }

        // ----- Infrastructure helpers ----------------------------------------

        private static GameObject CreateBox(string name, Transform parent, Vector3 position, Vector3 size, Color color)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = size;
            Tint(box, color);
            return box;
        }

        /// <summary>
        /// Tints through a serializable <see cref="GreyboxTint"/> helper, which applies a
        /// MaterialPropertyBlock (no per-object material instances, no leaked materials) and
        /// keeps the colour after the generated scene is saved and reopened.
        /// </summary>
        private static void Tint(GameObject go, Color color)
        {
            if (go == null)
            {
                return;
            }

            GreyboxTint tint = go.GetComponent<GreyboxTint>();
            if (tint == null)
            {
                tint = go.AddComponent<GreyboxTint>();
            }

            tint.SetColor(color);
        }

        private static GameManager FindExistingGameManager()
        {
#if UNITY_2023_1_OR_NEWER
            return UnityEngine.Object.FindFirstObjectByType<GameManager>();
#else
            return UnityEngine.Object.FindObjectOfType<GameManager>();
#endif
        }

        /// <summary>
        /// Assigns a private [SerializeField] by name. Bootstrap-only: keeps the runtime
        /// managers encapsulated while still allowing a code-built scene.
        /// </summary>
        private static void SetField(object target, string fieldName, object value)
        {
            if (target == null)
            {
                Debug.LogError("[SceneBootstrap] Cannot assign '" + fieldName + "': target is null.");
                return;
            }

            Type type = target.GetType();
            FieldInfo field = null;

            while (type != null && field == null)
            {
                field = type.GetField(fieldName,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                type = type.BaseType;
            }

            if (field == null)
            {
                throw new MissingFieldException(target.GetType().FullName, fieldName);
            }

            field.SetValue(target, value);
        }

        private static void SafeDestroy(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(target);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
