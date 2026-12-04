using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class StationNavMarkers : MonoBehaviour
{
    [SerializeField] private Camera worldCamera;
    [SerializeField] private StationNavMarker markerPrefab;
    [SerializeField] private float edgePadding = 60f;
    [SerializeField] private float onScreenMargin = 0f;
    [SerializeField] private bool showLabels = true;
    [SerializeField] private float fullGrowthSeconds = 25f;
    [SerializeField] private float startScale = 0.6f;
    [SerializeField] private float maxScale = 1.8f;
    [SerializeField] private AnimationCurve growthCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [SerializeField] private float minShake = 0f;
    [SerializeField] private float maxShake = 14f;
    [SerializeField] private float minShakeSpeed = 8f;
    [SerializeField] private float maxShakeSpeed = 40f;

    private class MarkerState
    {
        public StationNavMarker marker;
        public Vector3 baseScale = Vector3.one;
        public float waitStart = -1f;
        public float seed;
    }

    private RectTransform rect;
    private Camera canvasCamera;
    private readonly Dictionary<Transform, MarkerState> markers = new Dictionary<Transform, MarkerState>();
    private readonly HashSet<Transform> seen = new HashSet<Transform>();
    private readonly List<Transform> removeMarkers = new List<Transform>();

    //Find active camera
    private void Awake()
    {
        rect = (RectTransform)transform;
        if (worldCamera == null) worldCamera = Camera.main;

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            canvas = canvas.rootCanvas;
            canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }
    }

    //Update markers every frame
    private void LateUpdate()
    {
        if (worldCamera == null)
        {
            worldCamera = Camera.main;
            if (worldCamera == null) return;
        }

        bool hideAll = BuildMode.Active;

        //Check markers and update their positions, delete them, or create new ones
        seen.Clear();
        foreach (var station in WorkStation.All)
        {
            if (station == null) continue;

            //One marker per station
            Transform key = station.HasRoot ? station.Root : station.transform;
            if (key == null) continue;

            if (!markers.TryGetValue(key, out MarkerState state) || state.marker == null)
            {
                state = CreateMarker();
                markers[key] = state;
            }

            station.Marker = state.marker;
            if (!seen.Add(key)) continue;

            //Update marker position and label
            StationNavMarker marker = state.marker;
            marker.SetLabel(station.stationName);
            marker.SetArrow(station.markerImage);
            marker.SetTint(station.markerTint);

            if (marker.label != null) marker.label.gameObject.SetActive(showLabels);

            bool waiting = station.NeedsAttention;
            if (waiting)
            {
                if (state.waitStart < 0f) state.waitStart = Time.time;
            }
            else
            {
                state.waitStart = -1f;
            }

            float t = waiting
                ? Mathf.Clamp01((Time.time - state.waitStart) / Mathf.Max(0.01f, fullGrowthSeconds))
                : 0f;

            UpdateMarker(state, key.position, hideAll, waiting, t);
        }

        //Remove markers whose station no longer exists
        removeMarkers.Clear();
        foreach (var pair in markers)
            if (pair.Key == null || !seen.Contains(pair.Key)) removeMarkers.Add(pair.Key);

        foreach (var key in removeMarkers)
        {
            if (markers.TryGetValue(key, out MarkerState state) && state.marker != null)
                Destroy(state.marker.gameObject);
            markers.Remove(key);
        }
    }

    //Create a new marker
    private MarkerState CreateMarker()
    {
        StationNavMarker marker = Instantiate(markerPrefab, rect);

        //Markers are only visual
        foreach (var graphic in marker.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;

        marker.IsShown = true;

        return new MarkerState
        {
            marker = marker,
            baseScale = marker.transform.localScale,
            seed = Random.Range(0f, 100f)
        };
    }

    //Update the position of a marker based on the world position of the station
    private void UpdateMarker(MarkerState state, Vector3 worldPos, bool hideAll, bool waiting, float t)
    {
        StationNavMarker marker = state.marker;

        Vector3 sp = worldCamera.WorldToScreenPoint(worldPos);
        bool behind = sp.z < 0f;

        bool onScreen = !behind &&
                        sp.x >= -onScreenMargin && sp.x <= Screen.width + onScreenMargin &&
                        sp.y >= -onScreenMargin && sp.y <= Screen.height + onScreenMargin;

        //Only show while a customer is waiting and the station is off screen
        bool show = waiting && !hideAll && !onScreen;
        if (marker.IsShown != show){marker.IsShown = show;marker.gameObject.SetActive(show);}

        if (!show){marker.transform.localScale = state.baseScale * startScale;return;}

        //Area markers may sit in area
        Rect safe = Screen.safeArea;
        Rect bounds = new Rect(safe.x + edgePadding, safe.y + edgePadding, Mathf.Max(1f, safe.width - edgePadding * 2f),
                                Mathf.Max(1f, safe.height - edgePadding * 2f));

        Vector2 center = bounds.center;
        Vector2 dir = new Vector2(sp.x, sp.y) - center;
        if (behind) dir = -dir;
        if (dir.sqrMagnitude < 0.01f) dir = Vector2.up;

        //Slide along the direction until it hits the edge of the bounds
        float scaleX = Mathf.Abs(dir.x) > 0.0001f ? bounds.width * 0.5f / Mathf.Abs(dir.x) : float.MaxValue;
        float scaleY = Mathf.Abs(dir.y) > 0.0001f ? bounds.height * 0.5f / Mathf.Abs(dir.y) : float.MaxValue;
        Vector2 edgePoint = center + dir * Mathf.Min(scaleX, scaleY);

        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, edgePoint, canvasCamera, out Vector2 local);

        //Longer wait = bigger and shakier
        float g = Mathf.Clamp01(growthCurve.Evaluate(t));
        marker.transform.localScale = state.baseScale * Mathf.Lerp(startScale, maxScale, g);

        float magnitude = Mathf.Lerp(minShake, maxShake, g);
        float speed = Mathf.Lerp(minShakeSpeed, maxShakeSpeed, g);
        float noiseTime = Time.unscaledTime * speed;
        Vector2 shake = new Vector2(
            Mathf.PerlinNoise(noiseTime, state.seed) - 0.5f,
            Mathf.PerlinNoise(state.seed + 31.7f, noiseTime) - 0.5f) * 2f * magnitude;

        marker.transform.localPosition = local + shake;
    }
}