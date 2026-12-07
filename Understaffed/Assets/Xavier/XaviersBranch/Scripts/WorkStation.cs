using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;


public class WorkStation : MonoBehaviour, IInteractable
{
    [Header("Idle Glow")]
    public bool idleGlow = true;
    public Color glowColor = new Color(1f, 0.65f, 0.1f, 1f);
    [Range(0f, 1f)] public float glowStrength = 1f;
    [Range(1f, 6f)] public float glowIntensity = 2.5f;
    [Range(0f, 6f)] public float glowEmission = 1.5f;
    public float glowPulseSpeed = 1.2f;
    public bool attendedGlow = true;
    public Color attendedColor = new Color(0.2f, 1f, 0.3f, 1f);

    private const float RendererRefreshInterval = 1f;
    private enum VisualState { None, Glow, Attended, Alert }
    private VisualState visualState = VisualState.None;
    private float nextRefreshTime;

    public string stationName;
    public Color markerTint = Color.white;
    public string markerLabelOverride;
    public Sprite markerImage;
    public bool workerLeftOrRight;
    public bool idleFront;
    public string MarkerLabel =>
        string.IsNullOrEmpty(markerLabelOverride) ? stationName : markerLabelOverride;

    public GameObject stationOutline;
    public GameObject stationUI;
    [SerializeField]private Text stationText;
    public UpgradeManager upgradeManager;
    private Tutorial tutorial;
    public int buildCost = 100;

    public List<WorkStation> workStationsList = new List<WorkStation>();
    private static WorkStation selected;
    public static bool UIOpen => selected != null && selected.stationUI != null && selected.stationUI.activeSelf;

    [SerializeField] private Transform stationRoot;
    private Transform runtimeRoot;
    public bool HasRoot => runtimeRoot != null || stationRoot != null;
    public bool lockedInBuildMode = false;

    //Unmanned station.. get to it!!!
    public Color alertColor = new Color(1f, 0.25f, 0.25f, 1f);
    public float blinkInterval = 0.4f;
    [SerializeField] private List<GameObject> extraBlinkObjects = new List<GameObject>();

    // set by whatever spawns the nav marker for this station
    public StationNavMarker Marker { get; set; }

    private readonly HashSet<Object> attentionSources = new HashSet<Object>();
    public bool NeedsAttention => attentionSources.Count > 0;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private readonly List<Renderer> blinkRenderers = new List<Renderer>();
    private MaterialPropertyBlock blinkBlock;

    //A worker is standing at this station
    public bool IsAttended { get; private set; }
    public void SetAttended(bool attended) => IsAttended = attended;

    //Station blinks while any of them needs attention
    public void SetNeedsAttention(Object source, bool needs)
    {
        if (needs) attentionSources.Add(source);
        else attentionSources.Remove(source);
    }

    //Station root
    public Transform Root
    {
        get
        {
            if (runtimeRoot != null) return runtimeRoot;
            if (stationRoot != null) return stationRoot;
            Debug.LogWarning("WorkStation: Station Root not set on " + name + ", guessing the parent.", this);
            return transform.parent != null ? transform.parent : transform;
        }
    }

    public void SetRoot(Transform t) => runtimeRoot = t;

    public static readonly List<WorkStation> All = new List<WorkStation>();
    private void OnEnable()  => All.Add(this);
    private void OnDisable()
    {
        All.Remove(this);
        StopBlink();
    }
    //Close upgrade tab
    public static void CloseSelected() { if (selected != null) selected.ToggleSelected(false); }
    //Add other workstations refs and initialize basic variables
    public void Start()
    {
        stationText.text = stationName.ToString();
        stationUI.SetActive(false);
        stationOutline.SetActive(false);
        
        tutorial = FindAnyObjectByType<Tutorial>();
    }

    private void Update()
    {
        //No blinking while building
        VisualState want = VisualState.None;
        if (!BuildMode.Active)
        {
            if (NeedsAttention) want = VisualState.Alert;
            else if (IsAttended && attendedGlow) want = VisualState.Attended;
            else if (idleGlow) want = VisualState.Glow;
        }

        if (want == VisualState.None)
        {
            if (visualState != VisualState.None) StopBlink();
            return;
        }

        if (want != visualState)
        {
            if (visualState == VisualState.Alert && Marker != null) Marker.ClearAlert();
            visualState = want;
            GatherRenderers();
        }
        else if (Time.unscaledTime >= nextRefreshTime)
        {
            GatherRenderers();
        }

        if (visualState == VisualState.Alert)
        {
            bool red = Mathf.FloorToInt(Time.unscaledTime / blinkInterval) % 2 == 0;
            ApplyBlink(red);
            if (Marker != null) Marker.SetAlertState(red, alertColor);
        }
        else
        {
            Color baseGlow = visualState == VisualState.Attended ? attendedColor : glowColor;

            float t = Mathf.Sin(Time.unscaledTime * glowPulseSpeed) * 0.5f + 0.5f;
            float k = t * glowStrength;
            Color peak = baseGlow * glowIntensity;
            peak.a = 1f;
            Color tint = Color.Lerp(Color.white, peak, k);

            blinkBlock.Clear();
            blinkBlock.SetColor(ColorId, tint);
            blinkBlock.SetColor(BaseColorId, tint);
            blinkBlock.SetColor(EmissionId, baseGlow * (glowEmission * k));
            foreach (var r in blinkRenderers)
                if (r != null) r.SetPropertyBlock(blinkBlock);
        }
    }

    private void GatherRenderers()
    {
        nextRefreshTime = Time.unscaledTime + RendererRefreshInterval;
        if (blinkBlock == null) blinkBlock = new MaterialPropertyBlock();

        // gather now so upgrade visuals spawned later are included
        foreach (var r in blinkRenderers)
            if (r != null) r.SetPropertyBlock(null);
        blinkRenderers.Clear();

        AddRenderersFrom(BlinkRoot());
        foreach (var obj in extraBlinkObjects)
            if (obj != null) AddRenderersFrom(obj.transform);
    }

    private void AddRenderersFrom(Transform root)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            if (stationOutline != null && r.transform.IsChildOf(stationOutline.transform)) continue;
            if (!blinkRenderers.Contains(r)) blinkRenderers.Add(r);
        }
    }

    //Blinking come from
    private Transform BlinkRoot()
    {
        var placeable = GetComponentInParent<Placeable>();
        if (placeable != null) return placeable.transform;

        var mover = FindAnyObjectByType<StationMover>();
        if (mover != null) return mover.ResolveRoot(this);

        return HasRoot ? Root : transform;
    }

    //Apply colors
    private void ApplyBlink(bool red)
    {
        if (red) ApplyColor(alertColor);
        else ClearBlockOnRenderers();
    }

    private void ApplyColor(Color c)
    {
        blinkBlock.Clear();
        blinkBlock.SetColor(ColorId, c);
        blinkBlock.SetColor(BaseColorId, c);
        foreach (var r in blinkRenderers)
            if (r != null) r.SetPropertyBlock(blinkBlock);
    }

    private void ClearBlockOnRenderers()
    {
        foreach (var r in blinkRenderers)
            if (r != null) r.SetPropertyBlock(null);
    }

    //Stop blinking right now!!!!
    private void StopBlink()
    {
        if (visualState == VisualState.None) return;
        visualState = VisualState.None;
        ClearBlockOnRenderers();
        blinkRenderers.Clear();
        if (Marker != null) Marker.ClearAlert();
    }

    //What happens when interacted with
    public void Interact(RaycastHit hit)
    {
        if (PayWall.TabOpen || InGameSettings.SettingsIsOpen || DialogueManager.Blocking || IntroSequence.Playing) return;
        if (UIOpen && selected != this) return;

        Debug.Log($"{gameObject.name} was tapped at {hit.point}");
        ToggleSelected(true);

        //Tutorial
        if (tutorial != null) tutorial.NotifyAction(TutorialAction.SelectStation);
    }

    //Toggle view
    public void ToggleSelected(bool isSelected)
    {
        if (isSelected)
        {
            // Deselect every other station's visuals directly (no recursion)
            foreach (var station in All)
                if (station != this) station.SetVisuals(false);
            
            upgradeManager.audioSource.PlayOneShot(upgradeManager.openSound, 0.5f);
        }
        else
        {
            upgradeManager.audioSource.PlayOneShot(upgradeManager.closeSound, 0.5f);
        }
        SetVisuals(isSelected);
    }

    private void SetVisuals(bool isSelected)
    {
        stationUI.SetActive(isSelected);
        stationOutline.SetActive(isSelected);

        if (isSelected) selected = this;
        else if (selected == this) selected = null;
    }

    private void OnDestroy()
    {
        if (selected == this) selected = null;
    }

    public void SetHighlight(bool on)
    {
        if (stationOutline != null) stationOutline.SetActive(on);
    }
}