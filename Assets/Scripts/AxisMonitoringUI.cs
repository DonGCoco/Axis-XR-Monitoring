using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public partial class AxisMonitoringUI : MonoBehaviour
{
    private const string OnboardingKey = "AXIS_XR_ONBOARDING_SEEN_V6";

    private static readonly Color PanelColor =
        new Color(0.025f, 0.032f, 0.045f, 0.97f);

    private static readonly Color PanelSoftColor =
        new Color(0.045f, 0.058f, 0.078f, 0.96f);

    private static readonly Color TextPrimary =
        new Color(0.96f, 0.98f, 1f, 1f);

    private static readonly Color TextSecondary =
        new Color(0.67f, 0.72f, 0.78f, 1f);

    private static readonly Color HealthyColor =
        new Color(0.25f, 0.88f, 0.44f, 1f);

    private static readonly Color WarningColor =
        new Color(1f, 0.70f, 0.18f, 1f);

    private static readonly Color OfflineColor =
        new Color(1f, 0.28f, 0.30f, 1f);

    private static readonly Color AccentColor =
        new Color(0.26f, 0.65f, 1f, 1f);

    private CameraApiClient _apiClient;
    private Camera _camera;
    private bool _initialized;
    private int _onboardingStep;
    private const int OnboardingStepCount = 6;
    private bool _selectionPracticed;
    private bool _cameraPracticed;
    private GameObject _onboardingNextButton;

    private enum OverviewMode
    {
        SpatialPriority,
        List
    }

    private enum ListFilter
    {
        All,
        Attention,
        Healthy
    }

    private const int ListRowsPerPage = 6;

    private OverviewMode _overviewMode =
        OverviewMode.SpatialPriority;

    private ListFilter _listFilter = ListFilter.All;
    private int _listPage;
    private CameraData[] _overviewCameras;

    private GameObject _hudRoot;
    private GameObject _onboardingRoot;
    private GameObject _overviewRoot;
    private GameObject _previewRoot;
    private GameObject _detailsRoot;
    private GameObject _messageRoot;

    private Text _overviewButtonText;
    private readonly List<CardVisual> _cards = new List<CardVisual>();

    private class CardVisual
    {
        public CameraData data;
        public CanvasGroup group;
        public XRClickable clickable;
    }

    public static AxisMonitoringUI EnsureExists(CameraApiClient apiClient)
    {
        AxisMonitoringUI existing =
            FindFirstObjectByType<AxisMonitoringUI>();

        if (existing == null)
        {
            GameObject root = new GameObject("AxisMonitoringUI");
            existing = root.AddComponent<AxisMonitoringUI>();
        }

        existing.Initialize(apiClient);
        return existing;
    }

    public void Initialize(CameraApiClient apiClient)
    {
        if (apiClient != null)
            _apiClient = apiClient;

        if (_initialized)
            return;

        _initialized = true;
        StartCoroutine(Boot());
    }

    private IEnumerator Boot()
    {
        while (Camera.main == null)
            yield return null;

        _camera = Camera.main;

        // Hand-ray aiming, selection and visuals are provided by the
        // Meta Interaction SDK comprehensive rig already present in the scene.
        // Do not create a parallel custom ray system here.
        BuildHud();
        InitializeSpatialWorkflow();
        StartHealthAlerts();

        if (PlayerPrefs.GetInt(OnboardingKey, 0) == 0)
            BeginOnboarding();
        else
            ShowIdle();
    }

    private Font GetFont()
    {
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private void BuildHud()
    {
        if (_hudRoot != null)
            Destroy(_hudRoot);

        _hudRoot = new GameObject("PersistentHUD");
        _hudRoot.transform.SetParent(_camera.transform, false);

        GameObject overviewButton = CreateButtonCanvas(
            "OverviewButton",
            _hudRoot.transform,
            new Vector3(-0.06f, -0.22f, 0.82f),
            new Vector2(220f, 64f),
            "Overview",
            () =>
            {
                if (_overviewRoot != null)
                    CloseOverview();
                else
                    OpenOverview();
            });

        _overviewButtonText =
            overviewButton.GetComponentInChildren<Text>();

        CreateButtonCanvas(
            "HelpButton",
            _hudRoot.transform,
            new Vector3(0.14f, -0.22f, 0.82f),
            new Vector2(110f, 64f),
            "Help",
            BeginOnboarding);

        _hudRoot.SetActive(false);
    }

    private void ShowIdle()
    {
        if (_savingPosition) return;
        EndSpatialWorkflow();
        DestroyTransientUi();
        if (_hudRoot != null)
            _hudRoot.SetActive(true);

        if (_overviewButtonText != null)
            _overviewButtonText.text = "Overview";
    }

    private void BeginOnboarding()
    {
        if (_savingPosition) return;
        CloseHealthToast();
        _selectionPracticed = false;
        _cameraPracticed = false;
        ShowOnboarding(0);
    }

    public void ShowOnboarding(int step)
    {
        if (_savingPosition) return;
        EndSpatialWorkflow();
        _onboardingStep = Mathf.Clamp(step, 0, OnboardingStepCount - 1);
        _onboardingNextButton = null;
        DestroyTransientUi();

        if (_hudRoot != null)
            _hudRoot.SetActive(false);

        _onboardingRoot = CreateTutorialPanel("Onboarding", _onboardingStep, OnboardingStepCount);

        // Add hands-on practice before the three original explanation pages.
        // Their content, layout and order remain unchanged.
        if (_onboardingStep < 2)
            BuildOnboardingPractice(_onboardingStep);
        else if (_onboardingStep == OnboardingStepCount - 1)
            BuildOnboardingAlerts();
        else switch (_onboardingStep - 2)
        {
            case 0:
                AddText(
                    _onboardingRoot.transform,
                    "Find issues faster",
                    31,
                    FontStyle.Bold,
                    TextPrimary,
                    new Vector2(28f, -64f),
                    new Vector2(-28f, -104f));

                AddText(
                    _onboardingRoot.transform,
                    "In Spatial view, cameras that need attention move closer. Healthy cameras stay in the background.",
                    18,
                    FontStyle.Normal,
                    TextSecondary,
                    new Vector2(28f, -116f),
                    new Vector2(-28f, -166f));

                GameObject near = CreateRect(
                    _onboardingRoot.transform,
                    "NearExample",
                    new Vector2(270f, 82f),
                    new Vector2(-155f, -210f),
                    PanelSoftColor);

                AddText(
                    near.transform,
                    "■  ATTENTION",
                    18,
                    FontStyle.Bold,
                    OfflineColor,
                    new Vector2(18f, -16f),
                    new Vector2(-18f, -42f));

                AddText(
                    near.transform,
                    "Closer · more prominent",
                    15,
                    FontStyle.Normal,
                    TextPrimary,
                    new Vector2(18f, -48f),
                    new Vector2(-18f, -70f));

                GameObject far = CreateRect(
                    _onboardingRoot.transform,
                    "FarExample",
                    new Vector2(250f, 68f),
                    new Vector2(165f, -224f),
                    new Color(
                        PanelSoftColor.r,
                        PanelSoftColor.g,
                        PanelSoftColor.b,
                        0.72f));

                AddText(
                    far.transform,
                    "●  HEALTHY",
                    16,
                    FontStyle.Bold,
                    HealthyColor,
                    new Vector2(16f, -14f),
                    new Vector2(-16f, -38f));

                AddText(
                    far.transform,
                    "Farther · quieter",
                    14,
                    FontStyle.Normal,
                    TextSecondary,
                    new Vector2(16f, -40f),
                    new Vector2(-16f, -60f));
                break;

            case 1:
                AddText(
                    _onboardingRoot.transform,
                    "Point and pinch",
                    31,
                    FontStyle.Bold,
                    TextPrimary,
                    new Vector2(28f, -64f),
                    new Vector2(-28f, -104f));

                AddText(
                    _onboardingRoot.transform,
                    "Use either hand. Point the blue ray at an item, then pinch thumb and index finger to select.",
                    18,
                    FontStyle.Normal,
                    TextSecondary,
                    new Vector2(28f, -116f),
                    new Vector2(-28f, -166f));

                GameObject point = CreateRect(
                    _onboardingRoot.transform,
                    "PointStep",
                    new Vector2(610f, 58f),
                    new Vector2(0f, -204f),
                    PanelSoftColor);

                AddText(
                    point.transform,
                    "1   POINT",
                    18,
                    FontStyle.Bold,
                    AccentColor,
                    new Vector2(18f, -16f),
                    new Vector2(-430f, -42f));

                AddText(
                    point.transform,
                    "Aim at a camera, row, or button.",
                    16,
                    FontStyle.Normal,
                    TextPrimary,
                    new Vector2(170f, -16f),
                    new Vector2(-18f, -42f));

                GameObject pinch = CreateRect(
                    _onboardingRoot.transform,
                    "PinchStep",
                    new Vector2(610f, 58f),
                    new Vector2(0f, -274f),
                    PanelSoftColor);

                AddText(
                    pinch.transform,
                    "2   PINCH",
                    18,
                    FontStyle.Bold,
                    AccentColor,
                    new Vector2(18f, -16f),
                    new Vector2(-430f, -42f));

                AddText(
                    pinch.transform,
                    "Pinch once to open details.",
                    16,
                    FontStyle.Normal,
                    TextPrimary,
                    new Vector2(170f, -16f),
                    new Vector2(-18f, -42f));
                break;

            default:
                AddText(
                    _onboardingRoot.transform,
                    "Choose the view for the task",
                    31,
                    FontStyle.Bold,
                    TextPrimary,
                    new Vector2(28f, -64f),
                    new Vector2(-28f, -104f));

                AddText(
                    _onboardingRoot.transform,
                    "Spatial emphasizes urgency. List is the fast conventional view for many cameras.",
                    18,
                    FontStyle.Normal,
                    TextSecondary,
                    new Vector2(28f, -116f),
                    new Vector2(-28f, -166f));

                GameObject spatial = CreateRect(
                    _onboardingRoot.transform,
                    "SpatialMode",
                    new Vector2(610f, 58f),
                    new Vector2(0f, -204f),
                    PanelSoftColor);

                AddText(
                    spatial.transform,
                    "SPATIAL",
                    17,
                    FontStyle.Bold,
                    AccentColor,
                    new Vector2(18f, -16f),
                    new Vector2(-430f, -42f));

                AddText(
                    spatial.transform,
                    "Depth shows priority.",
                    16,
                    FontStyle.Normal,
                    TextPrimary,
                    new Vector2(170f, -16f),
                    new Vector2(-18f, -42f));

                GameObject list = CreateRect(
                    _onboardingRoot.transform,
                    "ListMode",
                    new Vector2(610f, 58f),
                    new Vector2(0f, -274f),
                    PanelSoftColor);

                AddText(
                    list.transform,
                    "LIST",
                    17,
                    FontStyle.Bold,
                    TextPrimary,
                    new Vector2(18f, -16f),
                    new Vector2(-430f, -42f));

                AddText(
                    list.transform,
                    "Counts, filters, and quick scanning.",
                    16,
                    FontStyle.Normal,
                    TextSecondary,
                    new Vector2(170f, -16f),
                    new Vector2(-18f, -42f));
                break;
        }

        CreateButton(
            _onboardingRoot.transform,
            "Skip",
            new Vector2(112f, 48f),
            new Vector2(-245f, -340f),
            FinishOnboarding,
            PanelSoftColor);

        if (_onboardingStep > 0)
        {
            CreateButton(
                _onboardingRoot.transform,
                "Back",
                new Vector2(112f, 48f),
                new Vector2(-110f, -340f),
                () => ShowOnboarding(_onboardingStep - 1),
                PanelSoftColor);
        }

        bool isLastStep = _onboardingStep == OnboardingStepCount - 1;
        string nextLabel = isLastStep ? "Start Monitoring" : "Next";

        _onboardingNextButton = CreateButton(
            _onboardingRoot.transform,
            nextLabel,
            new Vector2(
                isLastStep ? 190f : 130f,
                48f),
            new Vector2(220f, -340f),
            () =>
            {
                if (!CanAdvanceOnboarding())
                    return;

                if (_onboardingStep == OnboardingStepCount - 1)
                    FinishOnboarding();
                else
                    ShowOnboarding(_onboardingStep + 1);
            },
            AccentColor);
        RefreshOnboardingNextButton();
    }

    private bool CanAdvanceOnboarding()
    {
        return _onboardingStep == 0 ? _selectionPracticed :
            _onboardingStep == 1 ? _cameraPracticed : true;
    }

    private void RefreshOnboardingNextButton()
    {
        if (_onboardingNextButton == null)
            return;

        SetTutorialAdvanceEnabled(_onboardingNextButton, CanAdvanceOnboarding());
    }

    private void BuildOnboardingPractice(int step)
    {
        bool cameraPractice = step == 1;
        bool completed = cameraPractice ? _cameraPracticed : _selectionPracticed;
        Transform parent = _onboardingRoot.transform;

        AddText(parent,
            cameraPractice ? "Open a camera" : "Point and pinch",
            31, FontStyle.Bold, TextPrimary,
            new Vector2(28f, -64f), new Vector2(-28f, -104f));
        AddText(parent,
            cameraPractice
                ? "Select the practice camera to see its status."
                : "Point at the button. Pinch your thumb and index finger to select.",
            18, FontStyle.Normal, TextSecondary,
            new Vector2(28f, -116f), new Vector2(-28f, -166f));

        Text feedback = AddText(parent,
            completed ? "✓ Completed — select Next to continue."
                : "Try it now, or select Skip to start monitoring.",
            16, FontStyle.Normal, completed ? HealthyColor : TextSecondary,
            new Vector2(28f, -286f), new Vector2(-28f, -316f),
            TextAnchor.MiddleCenter);

        // Fixed practice content: never call the API or open real camera UI.
        GameObject practiceButton = null;
        practiceButton = CreateButton(parent,
            cameraPractice
                ? (completed
                    ? "Practice · Entrance Camera\n● Healthy · Camera is working normally."
                    : "Practice · Entrance Camera\n● HEALTHY · Select to view details")
                : (completed ? "✓ Selected" : "Try selecting"),
            new Vector2(590f, cameraPractice ? 90f : 64f),
            new Vector2(0f, cameraPractice ? -184f : -204f),
            () =>
            {
                if (_onboardingStep != step || practiceButton == null)
                    return;

                if (cameraPractice)
                    _cameraPracticed = true;
                else
                    _selectionPracticed = true;

                practiceButton.GetComponentInChildren<Text>().text = cameraPractice
                    ? "Practice · Entrance Camera\n● Healthy · Camera is working normally."
                    : "✓ Selected";
                feedback.text = cameraPractice
                    ? "✓ Camera opened — select Next to continue."
                    : "✓ Selected — select Next to continue.";
                feedback.color = HealthyColor;
                RefreshOnboardingNextButton();
            },
            cameraPractice ? PanelSoftColor : AccentColor);
    }

    private void AddStatusRow(
        Transform parent,
        string status,
        string description,
        Color statusColor,
        float top)
    {
        GameObject row = CreateRect(
            parent,
            "StatusRow_" + status,
            new Vector2(640f, 56f),
            new Vector2(0f, top),
            PanelSoftColor);

        AddText(
            row.transform,
            status,
            18,
            FontStyle.Bold,
            statusColor,
            new Vector2(18f, -16f),
            new Vector2(-400f, -42f));

        AddText(
            row.transform,
            description,
            17,
            FontStyle.Normal,
            TextPrimary,
            new Vector2(235f, -16f),
            new Vector2(-18f, -42f));
    }

    private void FinishOnboarding()
    {
        PlayerPrefs.SetInt(OnboardingKey, 1);
        PlayerPrefs.Save();
        OpenOverview();
    }

    public void OpenOverview()
    {
        if (_savingPosition) return;
        EndSpatialWorkflow();
        if (_apiClient == null)
        {
            ShowFriendlyError("Camera data service is not available.");
            return;
        }

        DestroyTransientUi();

        if (_hudRoot != null)
            _hudRoot.SetActive(false);

        ShowMessage("Updating camera status...");

        _apiClient.GetAllCameras(
            cameras =>
            {
                HideMessage();
                BuildOverview(cameras);
            },
            error =>
            {
                Debug.LogError($"OVERVIEW LOAD FAILED | {error}");
                ShowOverviewError();
            });
    }

    private void BuildOverview(CameraData[] cameras)
    {
        if (cameras == null || cameras.Length == 0)
        {
            ShowOverviewError();
            return;
        }

        _overviewCameras = cameras;
        Array.Sort(cameras, CompareCameraPriority);

        if (_overviewMode == OverviewMode.List)
        {
            BuildListOverview(cameras);
            return;
        }

        BuildSpatialOverview(cameras);
    }

    private void BuildSpatialOverview(CameraData[] cameras)
    {
        _overviewRoot = new GameObject("SpatialOverview");
        _overviewRoot.transform.position = _camera.transform.position;
        _overviewRoot.transform.rotation = _camera.transform.rotation;

        _cards.Clear();

        int total = CountValidCameras(cameras);
        int attention = CountAttentionCameras(cameras);
        int healthy = total - attention;

        GameObject summary =
            CreateCanvas(
                "SpatialSummary",
                new Vector2(540f, 74f),
                _overviewRoot.transform,
                new Vector3(0f, 0.29f, 0.96f),
                PanelSoftColor);

        AddText(
            summary.transform,
            $"{total} Cameras",
            23,
            FontStyle.Bold,
            TextPrimary,
            new Vector2(20f, -14f),
            new Vector2(-300f, -44f));

        AddText(
            summary.transform,
            $"{healthy} Healthy  ·  {attention} Attention",
            16,
            FontStyle.Bold,
            attention > 0 ? WarningColor : HealthyColor,
            new Vector2(245f, -17f),
            new Vector2(-20f, -43f),
            TextAnchor.UpperRight);

        AddText(
            summary.transform,
            "Closer = higher priority",
            13,
            FontStyle.Normal,
            TextSecondary,
            new Vector2(20f, -47f),
            new Vector2(-20f, -66f));

        Dictionary<string, int> totals =
            new Dictionary<string, int>();

        foreach (CameraData camera in cameras)
        {
            if (camera == null)
                continue;

            string status = NormalizeStatus(camera.status);

            if (!totals.ContainsKey(status))
                totals[status] = 0;

            totals[status]++;
        }

        Dictionary<string, int> counts =
            new Dictionary<string, int>();

        foreach (CameraData camera in cameras)
        {
            if (camera == null)
                continue;

            string status = NormalizeStatus(camera.status);

            if (!counts.ContainsKey(status))
                counts[status] = 0;

            int statusIndex = counts[status]++;
            int statusTotal = totals[status];

            CardVisual card =
                CreateSpatialCameraLabel(
                    _overviewRoot.transform,
                    camera,
                    GetOverviewPosition(
                        status,
                        statusIndex,
                        statusTotal));

            _cards.Add(card);
        }

        CreateButtonCanvas(
            "SpatialMode",
            _overviewRoot.transform,
            new Vector3(-0.10f, 0.19f, 0.90f),
            new Vector2(150f, 48f),
            "● Spatial",
            () => SetOverviewMode(
                OverviewMode.SpatialPriority));

        CreateButtonCanvas(
            "ListMode",
            _overviewRoot.transform,
            new Vector3(0.10f, 0.19f, 0.90f),
            new Vector2(130f, 48f),
            "List",
            () => SetOverviewMode(
                OverviewMode.List));

        CreateButtonCanvas(
            "OverviewClose",
            _overviewRoot.transform,
            new Vector3(-0.11f, -0.28f, 0.86f),
            new Vector2(120f, 52f),
            "Close",
            CloseOverview);

        CreateButtonCanvas(
            "OverviewHelp",
            _overviewRoot.transform,
            new Vector3(0.11f, -0.28f, 0.86f),
            new Vector2(120f, 52f),
            "Help",
            BeginOnboarding);
    }

    private void BuildListOverview(CameraData[] cameras)
    {
        List<CameraData> filtered =
            GetFilteredCameras(cameras);

        int total = CountValidCameras(cameras);
        int attention = CountAttentionCameras(cameras);
        int healthy = total - attention;

        int pageCount =
            Mathf.Max(
                1,
                Mathf.CeilToInt(
                    filtered.Count /
                    (float)ListRowsPerPage));

        _listPage =
            Mathf.Clamp(
                _listPage,
                0,
                pageCount - 1);

        _overviewRoot = CreateHeadLockedPanel(
            "ListOverview",
            new Vector2(900f, 680f),
            new Vector3(0f, 0f, 0.96f));

        _cards.Clear();

        AddText(
            _overviewRoot.transform,
            "CAMERA MONITORING",
            14,
            FontStyle.Bold,
            AccentColor,
            new Vector2(32f, -22f),
            new Vector2(-620f, -44f));

        AddText(
            _overviewRoot.transform,
            $"{total} Cameras",
            30,
            FontStyle.Bold,
            TextPrimary,
            new Vector2(32f, -52f),
            new Vector2(-580f, -92f));

        AddText(
            _overviewRoot.transform,
            $"{attention} Attention  ·  {healthy} Healthy",
            18,
            FontStyle.Bold,
            attention > 0 ? WarningColor : HealthyColor,
            new Vector2(310f, -60f),
            new Vector2(-250f, -88f));

        CreateButton(
            _overviewRoot.transform,
            "Spatial",
            new Vector2(120f, 44f),
            new Vector2(305f, -28f),
            () => SetOverviewMode(
                OverviewMode.SpatialPriority),
            PanelSoftColor);

        CreateButton(
            _overviewRoot.transform,
            "● List",
            new Vector2(110f, 44f),
            new Vector2(400f, -28f),
            () => SetOverviewMode(
                OverviewMode.List),
            AccentColor);

        CreateFilterButton(
            "All",
            $"{total}",
            ListFilter.All,
            -310f);

        CreateFilterButton(
            "Attention",
            $"{attention}",
            ListFilter.Attention,
            -115f);

        CreateFilterButton(
            "Healthy",
            $"{healthy}",
            ListFilter.Healthy,
            95f);

        AddText(
            _overviewRoot.transform,
            "CAMERA",
            13,
            FontStyle.Bold,
            TextSecondary,
            new Vector2(34f, -170f),
            new Vector2(-700f, -190f));

        AddText(
            _overviewRoot.transform,
            "NAME",
            13,
            FontStyle.Bold,
            TextSecondary,
            new Vector2(205f, -170f),
            new Vector2(-455f, -190f));

        AddText(
            _overviewRoot.transform,
            "STATUS",
            13,
            FontStyle.Bold,
            TextSecondary,
            new Vector2(450f, -170f),
            new Vector2(-250f, -190f));

        AddText(
            _overviewRoot.transform,
            "ISSUE",
            13,
            FontStyle.Bold,
            TextSecondary,
            new Vector2(650f, -170f),
            new Vector2(-34f, -190f),
            TextAnchor.UpperRight);

        int start =
            _listPage * ListRowsPerPage;

        int end =
            Mathf.Min(
                start + ListRowsPerPage,
                filtered.Count);

        float rowTop = -202f;
        float rowStep = 64f;

        if (filtered.Count == 0)
        {
            AddText(
                _overviewRoot.transform,
                "No cameras match this filter.",
                20,
                FontStyle.Normal,
                TextSecondary,
                new Vector2(34f, -245f),
                new Vector2(-34f, -285f),
                TextAnchor.UpperCenter);
        }
        else
        {
            for (int i = start; i < end; i++)
            {
                CardVisual row =
                    CreateListCameraRow(
                        _overviewRoot.transform,
                        filtered[i],
                        rowTop -
                        (i - start) * rowStep);

                _cards.Add(row);
            }
        }

        CreateButton(
            _overviewRoot.transform,
            "Close",
            new Vector2(110f, 46f),
            new Vector2(-385f, -620f),
            CloseOverview,
            PanelSoftColor);

        if (pageCount > 1)
        {
            CreateButton(
                _overviewRoot.transform,
                "Prev",
                new Vector2(100f, 46f),
                new Vector2(250f, -620f),
                () => ChangeListPage(-1),
                PanelSoftColor);

            CreateButton(
                _overviewRoot.transform,
                "Next",
                new Vector2(100f, 46f),
                new Vector2(365f, -620f),
                () => ChangeListPage(1),
                AccentColor);
        }

        AddText(
            _overviewRoot.transform,
            $"Page {_listPage + 1} / {pageCount}",
            15,
            FontStyle.Bold,
            TextSecondary,
            new Vector2(345f, -625f),
            new Vector2(-345f, -650f),
            TextAnchor.UpperCenter);
    }

    private void CreateFilterButton(
        string label,
        string count,
        ListFilter filter,
        float x)
    {
        bool selected =
            _listFilter == filter;

        string text =
            selected
                ? $"● {label}  {count}"
                : $"{label}  {count}";

        CreateButton(
            _overviewRoot.transform,
            text,
            new Vector2(
                filter == ListFilter.Attention
                    ? 175f
                    : 160f,
                46f),
            new Vector2(x, -118f),
            () => SetListFilter(filter),
            selected
                ? AccentColor
                : PanelSoftColor);
    }

    private void SetListFilter(
        ListFilter filter)
    {
        if (_listFilter == filter)
            return;

        _listFilter = filter;
        _listPage = 0;
        RebuildCurrentOverview();
    }

    private void ChangeListPage(int delta)
    {
        _listPage += delta;
        RebuildCurrentOverview();
    }

    private void RebuildCurrentOverview()
    {
        if (_overviewCameras == null ||
            _overviewCameras.Length == 0)
        {
            return;
        }

        if (_overviewRoot != null)
        {
            Destroy(_overviewRoot);
            _overviewRoot = null;
        }

        _cards.Clear();
        BuildOverview(_overviewCameras);
    }

    private List<CameraData> GetFilteredCameras(
        CameraData[] cameras)
    {
        List<CameraData> result =
            new List<CameraData>();

        foreach (CameraData camera in cameras)
        {
            if (camera == null)
                continue;

            string status =
                NormalizeStatus(camera.status);

            bool isAttention =
                status == "OFFLINE" ||
                status == "WARNING";

            if (_listFilter == ListFilter.Attention &&
                !isAttention)
            {
                continue;
            }

            if (_listFilter == ListFilter.Healthy &&
                status != "HEALTHY")
            {
                continue;
            }

            result.Add(camera);
        }

        result.Sort(CompareCameraPriority);
        return result;
    }

    private CardVisual CreateListCameraRow(
        Transform parent,
        CameraData camera,
        float top)
    {
        string status = NormalizeStatus(camera.status);
        Color statusColor = StatusColor(status);

        GameObject row =
            CreateRect(
                parent,
                $"Row_{camera.cameraId}",
                new Vector2(832f, 56f),
                new Vector2(0f, top),
                new Color(
                    PanelSoftColor.r,
                    PanelSoftColor.g,
                    PanelSoftColor.b,
                    0.82f));

        Image background =
            row.GetComponent<Image>();

        CreateRect(
            row.transform,
            "StatusAccent",
            new Vector2(5f, 56f),
            new Vector2(-413f, 0f),
            statusColor);

        AddText(
            row.transform,
            camera.cameraId,
            17,
            FontStyle.Bold,
            TextPrimary,
            new Vector2(18f, -16f),
            new Vector2(-650f, -42f));

        AddText(
            row.transform,
            camera.name,
            16,
            FontStyle.Normal,
            TextPrimary,
            new Vector2(185f, -16f),
            new Vector2(-405f, -42f));

        AddText(
            row.transform,
            StatusSymbol(status) + " " + status,
            15,
            FontStyle.Bold,
            statusColor,
            new Vector2(430f, -16f),
            new Vector2(-205f, -42f));

        AddText(
            row.transform,
            GetIssueSummary(camera),
            15,
            FontStyle.Normal,
            status == "HEALTHY"
                ? TextSecondary
                : TextPrimary,
            new Vector2(610f, -16f),
            new Vector2(-18f, -42f),
            TextAnchor.UpperRight);

        XRClickable clickable =
            AddClickable(
                row,
                background,
                () => ShowDetails(camera),
                background.color,
                new Color(0.12f, 0.20f, 0.28f, 0.96f));

        return new CardVisual
        {
            data = camera,
            group = null,
            clickable = clickable
        };
    }

    private void SetOverviewMode(
        OverviewMode mode)
    {
        if (_overviewMode == mode)
            return;

        _overviewMode = mode;

        if (mode == OverviewMode.List)
            _listPage = 0;

        RebuildCurrentOverview();
    }

    private static int CompareCameraPriority(
        CameraData a,
        CameraData b)
    {
        int rankCompare =
            StatusRank(a?.status).CompareTo(
                StatusRank(b?.status));

        if (rankCompare != 0)
            return rankCompare;

        return string.Compare(
            a?.cameraId,
            b?.cameraId,
            StringComparison.OrdinalIgnoreCase);
    }

    private static int StatusRank(string status)
    {
        switch (NormalizeStatus(status))
        {
            case "OFFLINE":
                return 0;
            case "WARNING":
                return 1;
            default:
                return 2;
        }
    }

    private int CountValidCameras(
        CameraData[] cameras)
    {
        int count = 0;

        foreach (CameraData camera in cameras)
        {
            if (camera != null)
                count++;
        }

        return count;
    }

    private int CountAttentionCameras(
        CameraData[] cameras)
    {
        int count = 0;

        foreach (CameraData camera in cameras)
        {
            if (camera == null)
                continue;

            string status =
                NormalizeStatus(camera.status);

            if (status == "OFFLINE" ||
                status == "WARNING")
            {
                count++;
            }
        }

        return count;
    }

    private string GetIssueSummary(
        CameraData camera)
    {
        string status =
            NormalizeStatus(camera.status);

        if (status == "OFFLINE")
            return "No connection";

        if (status == "WARNING")
        {
            if (camera.issues != null && camera.issues.Length > 0)
                return HealthIssueText(camera);
            if (camera.temperatureAvailable &&
                camera.temperature >= 70f)
            {
                return $"Temp {camera.temperature:0} C";
            }

            if (!camera.storageHealthy)
                return "Storage issue";

            return "Attention";
        }

        return status == "UNKNOWN" ? "Status unavailable" : "—";
    }

    private static string NormalizeStatus(string status)
    {
        return string.IsNullOrWhiteSpace(status)
            ? "UNKNOWN"
            : status.Trim().ToUpperInvariant();
    }

    private float GetCenteredRowX(
        int index,
        int total,
        float spacing)
    {
        return (index - (total - 1) * 0.5f) * spacing;
    }

    private Vector3 GetOverviewPosition(
        string status,
        int index,
        int total)
    {
        switch (status)
        {
            case "OFFLINE":
                return new Vector3(
                    -0.22f +
                    GetCenteredRowX(
                        index,
                        total,
                        0.34f),
                    0.07f,
                    0.76f);

            case "WARNING":
                return new Vector3(
                    0.18f +
                    GetCenteredRowX(
                        index,
                        total,
                        0.33f),
                    -0.055f,
                    0.92f);

            default:
                return new Vector3(
                    -0.04f +
                    GetCenteredRowX(
                        index,
                        total,
                        0.30f),
                    -0.19f,
                    1.12f);
        }
    }

    private CardVisual CreateSpatialCameraLabel(
        Transform parent,
        CameraData camera,
        Vector3 localPosition)
    {
        string status = NormalizeStatus(camera.status);
        Color statusColor = StatusColor(status);

        bool healthy =
            status == "HEALTHY";

        Vector2 size =
            healthy
                ? new Vector2(205f, 82f)
                : new Vector2(245f, 112f);

        Color normalColor =
            healthy
                ? new Color(
                    PanelSoftColor.r,
                    PanelSoftColor.g,
                    PanelSoftColor.b,
                    0.72f)
                : new Color(
                    PanelSoftColor.r,
                    PanelSoftColor.g,
                    PanelSoftColor.b,
                    0.92f);

        GameObject label =
            CreateCanvas(
                $"Spatial_{camera.cameraId}",
                size,
                parent,
                localPosition,
                normalColor);

        CanvasGroup group =
            label.AddComponent<CanvasGroup>();

        Image background =
            label.transform.Find("Background")
                .GetComponent<Image>();

        AddText(
            label.transform,
            camera.cameraId,
            healthy ? 18 : 21,
            FontStyle.Bold,
            TextPrimary,
            new Vector2(16f, -13f),
            new Vector2(-16f, -40f));

        AddText(
            label.transform,
            StatusSymbol(status) + " " +
            (healthy
                ? "Healthy"
                : GetIssueSummary(camera)),
            healthy ? 14 : 17,
            FontStyle.Bold,
            statusColor,
            new Vector2(16f, -45f),
            new Vector2(-16f, healthy ? -69f : -73f));

        if (!healthy)
        {
            AddText(
                label.transform,
                status == "OFFLINE"
                    ? "Offline"
                    : "Needs attention",
                13,
                FontStyle.Normal,
                TextSecondary,
                new Vector2(16f, -79f),
                new Vector2(-16f, -101f));
        }

        XRClickable clickable =
            AddClickable(
                label,
                background,
                () => ShowDetails(camera),
                normalColor,
                new Color(
                    0.10f,
                    0.16f,
                    0.22f,
                    0.96f));

        return new CardVisual
        {
            data = camera,
            group = group,
            clickable = clickable
        };
    }

    private void SelectCamera(CameraData camera)
    {
        foreach (CardVisual card in _cards)
        {
            if (card.group != null)
            {
                card.group.alpha =
                    card.data.cameraId == camera.cameraId
                        ? 1f
                        : 0.28f;
            }
        }

        ShowQuickPreview(camera);
    }

    private void ShowQuickPreview(CameraData camera)
    {
        if (_previewRoot != null)
            Destroy(_previewRoot);

        _previewRoot = CreateHeadLockedPanel(
            "QuickPreview",
            new Vector2(520f, 270f),
            new Vector3(0f, -0.19f, 0.82f));

        string status = NormalizeStatus(camera.status);

        AddText(
            _previewRoot.transform,
            camera.cameraId,
            31,
            FontStyle.Bold,
            TextPrimary,
            new Vector2(26f, -22f),
            new Vector2(-26f, -65f));

        AddText(
            _previewRoot.transform,
            camera.name,
            22,
            FontStyle.Normal,
            TextSecondary,
            new Vector2(26f, -68f),
            new Vector2(-26f, -104f));

        AddText(
            _previewRoot.transform,
            StatusSymbol(status) + " " + status,
            23,
            FontStyle.Bold,
            StatusColor(status),
            new Vector2(26f, -112f),
            new Vector2(-26f, -150f));

        CreateButton(
            _previewRoot.transform,
            "View Details",
            new Vector2(220f, 60f),
            new Vector2(125f, -222f),
            () => ShowDetails(camera),
            AccentColor);

        CreateButton(
            _previewRoot.transform,
            "Back",
            new Vector2(120f, 60f),
            new Vector2(-155f, -222f),
            ClearSelection,
            PanelSoftColor);
    }

    private void ClearSelection()
    {
        if (_previewRoot != null)
        {
            Destroy(_previewRoot);
            _previewRoot = null;
        }

        foreach (CardVisual card in _cards)
        {
            if (card.group != null)
                card.group.alpha = 1f;
        }
    }

    public void ShowScannedCamera(CameraData camera)
    {
        if (camera == null)
            return;

        if (CompleteNavigationTutorialFromScan(camera)) return;
        StartCoroutine(ShowScanConfirmation(camera));
    }

    private IEnumerator ShowScanConfirmation(CameraData camera)
    {
        EndSpatialWorkflow();
        int confirmationVersion = SpatialWorkflowVersion;
        DestroyTransientUi();

        if (_hudRoot != null)
            _hudRoot.SetActive(false);

        ShowMessage($"✓ Camera identified\n{camera.cameraId}");
        yield return new WaitForSeconds(0.75f);
        if (confirmationVersion != SpatialWorkflowVersion) yield break;
        HideMessage();
        ShowDetails(camera);
    }

    public void ShowDetails(CameraData camera)
    {
        if (_savingPosition) return;
        if (camera != null && _healthLatest.TryGetValue(camera.cameraId ?? "", out CameraData current))
            camera = current;
        StopLiveView();
        EndSpatialWorkflow();
        if (camera == null)
            return;

        _healthDetailsSignature = HealthDetailsSignature(camera);

        if (_overviewRoot != null)
        {
            Destroy(_overviewRoot);
            _overviewRoot = null;
            _cards.Clear();
        }

        if (_previewRoot != null)
        {
            Destroy(_previewRoot);
            _previewRoot = null;
        }

        if (_detailsRoot != null)
            Destroy(_detailsRoot);

        if (_hudRoot != null)
            _hudRoot.SetActive(false);

        _detailsRoot = CreateHeadLockedPanel(
            "CameraDetails",
            new Vector2(680f, 640f),
            new Vector3(0f, 0f, 0.92f));

        string status = NormalizeStatus(camera.status);

        AddText(
            _detailsRoot.transform,
            camera.name,
            32,
            FontStyle.Bold,
            TextPrimary,
            new Vector2(30f, -24f),
            new Vector2(-220f, -66f));

        AddText(
            _detailsRoot.transform,
            camera.cameraId,
            19,
            FontStyle.Normal,
            TextSecondary,
            new Vector2(30f, -68f),
            new Vector2(-220f, -100f));

        AddText(
            _detailsRoot.transform,
            StatusSymbol(status) + " " + status,
            22,
            FontStyle.Bold,
            StatusColor(status),
            new Vector2(430f, -32f),
            new Vector2(-30f, -72f));

        if (status == "OFFLINE")
            BuildOfflineDetails(camera);
        else if (status == "WARNING")
            BuildWarningDetails(camera);
        else if (status == "HEALTHY")
            BuildHealthyDetails(camera);
        else
            BuildUnknownHealthDetails(camera);

        _detailsCameraId = camera.cameraId;
        _locationStatus = AddText(_detailsRoot.transform, "Loading position…", 17, FontStyle.Normal,
            TextSecondary, new Vector2(30f, -438f), new Vector2(-30f, -466f));

        CreateButton(_detailsRoot.transform, "Locate", new Vector2(180f, 54f),
            new Vector2(-210f, -480f), () => BeginLocate(camera), AccentColor);
        CreateButton(_detailsRoot.transform, "Register by QR", new Vector2(200f, 54f),
            new Vector2(0f, -480f), () => BeginRegistration(camera), PanelSoftColor);
        CreateButton(_detailsRoot.transform, "Locations", new Vector2(180f, 54f),
            new Vector2(210f, -480f), () => ShowLocationSettings(camera), PanelSoftColor);

        CreateButton(
            _detailsRoot.transform,
            "Live View",
            new Vector2(165f, 58f),
            new Vector2(0f, -575f),
            () => ShowLiveView(camera),
            PanelSoftColor);

        CreateButton(
            _detailsRoot.transform,
            "Overview",
            new Vector2(170f, 58f),
            new Vector2(210f, -575f),
            OpenOverview,
            AccentColor);

        CreateButton(
            _detailsRoot.transform,
            "Close",
            new Vector2(120f, 58f),
            new Vector2(-240f, -575f),
            ShowIdle,
            PanelSoftColor);
    }

    private void BuildHealthyDetails(CameraData camera)
    {
        if (camera.vapixTelemetry)
        {
            BuildVapixHealthyDetails(camera);
            return;
        }

        AddSectionLabel("HEALTH", -128f);

        string temperature =
            camera.temperatureAvailable
                ? $"{camera.temperature:0.0} C"
                : "N/A";

        AddDetailRows(
            camera,
            -165f,
            new[]
            {
                $"Temperature|{temperature}",
                $"Storage|{(camera.storageHealthy ? "Healthy" : "Problem")}",
                $"Uptime|{FormatUptime(camera.uptime)}",
                $"Model|{camera.model}",
                $"OS|{camera.osVersion}",
                $"Updated|{FormatServerTime(camera.serverTime)}"
            });
    }

    private void BuildWarningDetails(CameraData camera)
    {
        AddSectionLabel("ISSUE", -128f);

        string issueTitle = "Attention required";
        string issueValue = "";

        if (camera.issues != null && camera.issues.Length > 0)
        {
            issueTitle = "Reported camera issues";
            issueValue = HealthIssueText(camera);
        }
        else if (camera.temperatureAvailable &&
            camera.temperature >= 70f)
        {
            issueTitle = "High temperature";
            issueValue = $"{camera.temperature:0.0} C";
        }
        else if (!camera.storageHealthy)
        {
            issueTitle = "Storage problem";
            issueValue = "Check device storage";
        }

        GameObject issueBox =
            CreateRect(
                _detailsRoot.transform,
                "IssueBox",
                new Vector2(620f, 150f),
                new Vector2(0f, -162f),
                new Color(0.22f, 0.14f, 0.035f, 0.96f));

        AddText(
            issueBox.transform,
            issueTitle,
            24,
            FontStyle.Bold,
            WarningColor,
            new Vector2(20f, -14f),
            new Vector2(-20f, -48f));

        AddText(
            issueBox.transform,
            issueValue,
            20,
            FontStyle.Normal,
            TextPrimary,
            new Vector2(20f, -51f),
            new Vector2(-20f, -138f));

        AddSectionLabel("OTHER HEALTH", -325f);

        AddDetailRows(
            camera,
            -355f,
            new[]
            {
                $"Storage|{(camera.storageHealthy ? "Healthy" : "Problem")}",
                $"Uptime|{FormatUptime(camera.uptime)}",
                $"Updated|{FormatServerTime(camera.serverTime)}"
            },
            25f);
    }

    private void BuildOfflineDetails(CameraData camera)
    {
        AddSectionLabel("STATUS", -140f);

        AddText(
            _detailsRoot.transform,
            "Camera unavailable",
            30,
            FontStyle.Bold,
            OfflineColor,
            new Vector2(30f, -180f),
            new Vector2(-30f, -225f));

        AddText(
            _detailsRoot.transform,
            "No current telemetry can be retrieved.\n\nLast update: " +
            FormatServerTime(camera.serverTime),
            22,
            FontStyle.Normal,
            TextSecondary,
            new Vector2(30f, -245f),
            new Vector2(-30f, -355f));
    }

    private void AddSectionLabel(string label, float top)
    {
        AddText(
            _detailsRoot.transform,
            label,
            17,
            FontStyle.Bold,
            TextSecondary,
            new Vector2(30f, top),
            new Vector2(-30f, top - 28f));
    }

    private void AddDetailRows(
        CameraData camera,
        float startTop,
        string[] rows,
        float rowHeight = 38f)
    {
        float top = startTop;

        foreach (string row in rows)
        {
            string[] parts = row.Split('|');
            if (parts.Length != 2)
                continue;

            AddText(
                _detailsRoot.transform,
                parts[0],
                20,
                FontStyle.Normal,
                TextSecondary,
                new Vector2(30f, top),
                new Vector2(-360f, top - 30f));

            AddText(
                _detailsRoot.transform,
                parts[1],
                20,
                FontStyle.Bold,
                TextPrimary,
                new Vector2(340f, top),
                new Vector2(-30f, top - 30f));

            top -= rowHeight;
        }
    }

    private void CloseOverview()
    {
        if (_overviewRoot != null)
        {
            Destroy(_overviewRoot);
            _overviewRoot = null;
        }

        if (_previewRoot != null)
        {
            Destroy(_previewRoot);
            _previewRoot = null;
        }

        _cards.Clear();
        _overviewCameras = null;
        _listPage = 0;
        _listFilter = ListFilter.All;

        if (_hudRoot != null)
            _hudRoot.SetActive(true);

        if (_overviewButtonText != null)
            _overviewButtonText.text = "Overview";
    }

    private void ShowOverviewError()
    {
        HideMessage();

        _messageRoot = CreateHeadLockedPanel(
            "OverviewError",
            new Vector2(520f, 250f),
            new Vector3(0f, 0f, 0.88f));

        AddText(
            _messageRoot.transform,
            "Unable to retrieve camera status",
            27,
            FontStyle.Bold,
            TextPrimary,
            new Vector2(26f, -30f),
            new Vector2(-26f, -75f));

        AddText(
            _messageRoot.transform,
            "Check the Quest Wi-Fi connection and try again.",
            21,
            FontStyle.Normal,
            TextSecondary,
            new Vector2(26f, -92f),
            new Vector2(-26f, -145f));

        CreateButton(
            _messageRoot.transform,
            "Retry",
            new Vector2(160f, 58f),
            new Vector2(135f, -182f),
            OpenOverview,
            AccentColor);

        CreateButton(
            _messageRoot.transform,
            "Close",
            new Vector2(120f, 58f),
            new Vector2(-165f, -182f),
            ShowIdle,
            PanelSoftColor);
    }

    public void ShowFriendlyError(string message)
    {
        Debug.LogError(message);
        DestroyTransientUi();

        if (_hudRoot != null)
            _hudRoot.SetActive(false);

        _messageRoot = CreateHeadLockedPanel(
            "FriendlyError",
            new Vector2(540f, 260f),
            new Vector3(0f, 0f, 0.9f));

        AddText(
            _messageRoot.transform,
            "Unable to retrieve camera data",
            28,
            FontStyle.Bold,
            TextPrimary,
            new Vector2(26f, -30f),
            new Vector2(-26f, -78f));

        AddText(
            _messageRoot.transform,
            "Check Wi-Fi and try again.",
            22,
            FontStyle.Normal,
            TextSecondary,
            new Vector2(26f, -100f),
            new Vector2(-26f, -145f));

        CreateButton(
            _messageRoot.transform,
            "Close",
            new Vector2(130f, 58f),
            new Vector2(0f, -192f),
            ShowIdle,
            PanelSoftColor);
    }

    private void ShowMessage(string text)
    {
        HideMessage();

        _messageRoot = CreateHeadLockedPanel(
            "SystemMessage",
            new Vector2(430f, 150f),
            new Vector3(0f, 0f, 0.82f));

        AddText(
            _messageRoot.transform,
            text,
            25,
            FontStyle.Bold,
            TextPrimary,
            new Vector2(24f, -34f),
            new Vector2(-24f, -115f),
            TextAnchor.MiddleCenter);
    }

    private void HideMessage()
    {
        if (_messageRoot != null)
        {
            Destroy(_messageRoot);
            _messageRoot = null;
        }
    }

    private void DestroyTransientUi()
    {
        HideWorldGuides();
        StopLiveView();
        if (_onboardingRoot != null)
        {
            Destroy(_onboardingRoot);
            _onboardingRoot = null;
        }

        if (_overviewRoot != null)
        {
            Destroy(_overviewRoot);
            _overviewRoot = null;
        }

        if (_previewRoot != null)
        {
            Destroy(_previewRoot);
            _previewRoot = null;
        }

        if (_detailsRoot != null)
        {
            Destroy(_detailsRoot);
            _detailsRoot = null;
        }

        HideMessage();
        _cards.Clear();
    }

    private GameObject CreateHeadLockedPanel(
        string name,
        Vector2 size,
        Vector3 localPosition)
    {
        return CreateCanvas(
            name,
            size,
            _camera.transform,
            localPosition,
            PanelColor);
    }

    private GameObject CreateCanvas(
        string name,
        Vector2 size,
        Transform parent,
        Vector3 localPosition,
        Color backgroundColor)
    {
        GameObject root = new GameObject(
            name,
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler));

        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPosition;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one * 0.001f;

        RectTransform rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = size;

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 100;

        GameObject background = new GameObject(
            "Background",
            typeof(RectTransform),
            typeof(Image));

        background.transform.SetParent(root.transform, false);

        RectTransform bgRect =
            background.GetComponent<RectTransform>();

        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        background.GetComponent<Image>().color =
            backgroundColor;

        return root;
    }

    private GameObject CreateRect(
        Transform parent,
        string name,
        Vector2 size,
        Vector2 anchoredPosition,
        Color color)
    {
        GameObject rectObject = new GameObject(
            name,
            typeof(RectTransform),
            typeof(Image));

        rectObject.transform.SetParent(parent, false);

        RectTransform rect =
            rectObject.GetComponent<RectTransform>();

        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPosition;

        rectObject.GetComponent<Image>().color = color;
        return rectObject;
    }

    private GameObject CreateButtonCanvas(
        string name,
        Transform parent,
        Vector3 localPosition,
        Vector2 size,
        string label,
        Action onClick)
    {
        GameObject root =
            CreateCanvas(
                name,
                size,
                parent,
                localPosition,
                PanelSoftColor);

        Image background =
            root.transform.Find("Background")
                .GetComponent<Image>();

        float verticalInset = Mathf.Min(10f, size.y * 0.18f);

        AddText(
            root.transform,
            label,
            21,
            FontStyle.Bold,
            TextPrimary,
            new Vector2(12f, -verticalInset),
            new Vector2(-12f, -(size.y - verticalInset)),
            TextAnchor.MiddleCenter);

        AddClickable(
            root,
            background,
            onClick,
            PanelSoftColor,
            new Color(0.12f, 0.20f, 0.28f, 0.98f));

        return root;
    }

    private GameObject CreateButton(
        Transform parent,
        string label,
        Vector2 size,
        Vector2 anchoredPosition,
        Action onClick,
        Color backgroundColor)
    {
        GameObject button = CreateRect(
            parent,
            $"Button_{label}",
            size,
            anchoredPosition,
            backgroundColor);

        float verticalInset = Mathf.Min(9f, size.y * 0.18f);

        AddText(
            button.transform,
            label,
            19,
            FontStyle.Bold,
            TextPrimary,
            new Vector2(10f, -verticalInset),
            new Vector2(-10f, -(size.y - verticalInset)),
            TextAnchor.MiddleCenter);

        AddClickable(
            button,
            button.GetComponent<Image>(),
            onClick,
            backgroundColor,
            new Color(
                Mathf.Min(1f, backgroundColor.r + 0.10f),
                Mathf.Min(1f, backgroundColor.g + 0.10f),
                Mathf.Min(1f, backgroundColor.b + 0.10f),
                backgroundColor.a));

        return button;
    }

    private XRClickable AddClickable(
        GameObject objectRoot,
        Image targetImage,
        Action onClick,
        Color normalColor,
        Color hoverColor)
    {
        RectTransform rect =
            objectRoot.GetComponent<RectTransform>();

        BoxCollider collider =
            objectRoot.GetComponent<BoxCollider>();

        if (collider == null)
            collider = objectRoot.AddComponent<BoxCollider>();

        collider.size =
            new Vector3(
                rect.rect.width,
                rect.rect.height,
                12f);

        collider.isTrigger = true;

        XRClickable clickable =
            objectRoot.GetComponent<XRClickable>();

        if (clickable == null)
            clickable = objectRoot.AddComponent<XRClickable>();

        clickable.Initialize(
            targetImage,
            onClick,
            normalColor,
            hoverColor);

        // Use Meta Interaction SDK for ray hit testing and pinch selection.
        // ColliderSurface adapts this existing collider into an SDK ISurface.
        Oculus.Interaction.Surfaces.ColliderSurface surface =
            objectRoot.GetComponent<
                Oculus.Interaction.Surfaces.ColliderSurface>();

        if (surface == null)
        {
            surface =
                objectRoot.AddComponent<
                    Oculus.Interaction.Surfaces.ColliderSurface>();

            surface.InjectAllColliderSurface(collider);
        }

        Oculus.Interaction.RayInteractable rayInteractable =
            objectRoot.GetComponent<
                Oculus.Interaction.RayInteractable>();

        if (rayInteractable == null)
        {
            rayInteractable =
                objectRoot.AddComponent<
                    Oculus.Interaction.RayInteractable>();

            rayInteractable.InjectAllRayInteractable(surface);
        }

        MetaRayInteractableBridge bridge =
            objectRoot.GetComponent<
                MetaRayInteractableBridge>();

        if (bridge == null)
        {
            bridge =
                objectRoot.AddComponent<
                    MetaRayInteractableBridge>();
        }

        bridge.Configure(
            rayInteractable,
            clickable);

        return clickable;
    }

    private Text AddText(
        Transform parent,
        string textValue,
        int fontSize,
        FontStyle fontStyle,
        Color color,
        Vector2 topLeft,
        Vector2 bottomRight,
        TextAnchor alignment = TextAnchor.UpperLeft)
    {
        GameObject textObject = new GameObject(
            "Text",
            typeof(RectTransform),
            typeof(Text));

        textObject.transform.SetParent(parent, false);

        RectTransform rect =
            textObject.GetComponent<RectTransform>();

        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin =
            new Vector2(topLeft.x, bottomRight.y);
        rect.offsetMax =
            new Vector2(bottomRight.x, topLeft.y);

        Text text = textObject.GetComponent<Text>();
        text.font = GetFont();
        text.fontSize = fontSize;
        text.fontStyle = fontStyle;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow =
            HorizontalWrapMode.Wrap;
        text.verticalOverflow =
            VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(12, fontSize - 6);
        text.resizeTextMaxSize = fontSize;
        text.raycastTarget = false;
        text.text = textValue;

        return text;
    }

    private void AddStatusLegend(
        Transform parent,
        string label,
        Color color,
        float top)
    {
        AddText(
            parent,
            label,
            23,
            FontStyle.Bold,
            color,
            new Vector2(40f, top),
            new Vector2(-430f, top - 40f));
    }

    private static string StatusSymbol(string status)
    {
        switch (NormalizeStatus(status))
        {
            case "OFFLINE":
                return "■";
            case "WARNING":
                return "▲";
            case "HEALTHY":
                return "●";
            default:
                return "?";
        }
    }

    private static Color StatusColor(string status)
    {
        switch (NormalizeStatus(status))
        {
            case "OFFLINE":
                return OfflineColor;
            case "WARNING":
                return WarningColor;
            case "HEALTHY":
                return HealthyColor;
            default:
                return TextSecondary;
        }
    }

    private static string FormatServerTime(string serverTime)
    {
        if (string.IsNullOrWhiteSpace(serverTime))
            return "N/A";

        if (DateTime.TryParse(
            serverTime,
            null,
            System.Globalization.DateTimeStyles.RoundtripKind,
            out DateTime parsed))
        {
            return parsed
                .ToLocalTime()
                .ToString("HH:mm:ss");
        }

        return serverTime;
    }

    private static string FormatUptime(int seconds)
    {
        if (seconds < 0)
            return "N/A";

        int days = seconds / 86400;
        int hours = (seconds % 86400) / 3600;
        int minutes = (seconds % 3600) / 60;

        if (days > 0)
            return $"{days}d {hours}h {minutes}m";

        if (hours > 0)
            return $"{hours}h {minutes}m";

        return $"{minutes}m";
    }
}


