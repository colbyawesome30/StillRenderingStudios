using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HexagonFlipper : MonoBehaviour
{
    public enum FlipAxis
    {
        Local_X,
        Local_Y,
        Local_Z
    }
    
    [SerializeField] private Transform[] partsToFlip;
    [SerializeField] private FlipAxis axis = FlipAxis.Local_X;
    [SerializeField] private float flipDuration = 0.6f;
    [SerializeField] private AnimationCurve flipEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private Transform[] risingObjects;
    [SerializeField] private float hideDepth = 3f;
    [SerializeField, Range(0.001f, 1f)] private float hiddenScale = 0.01f;
    [SerializeField] private bool deactivateWhileHidden = true;
    [SerializeField] private float riseDuration = 0.8f;
    [SerializeField] private float riseDelay = 0f;
    [SerializeField] private float staggerBetweenObjects = 0.1f;
    [SerializeField] private AnimationCurve riseEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private string customSaveID = "";

    public bool IsFlipped { get; private set; }
    public bool IsBusy => _routine != null;
    private string _saveKey;
    private Coroutine _routine;
    private bool _resetQueued;
    private Transform[] _parts;
    private Vector3[] _partPivots;
    private Vector3 _axisWorld;
    private Transform[] _risers;
    private Vector3[] _riserOriginalPos;
    private Vector3[] _riserOriginalScale;

    private void Awake()
    {
        BuildSaveKey();
        CacheParts();
        CacheRisers();
    }

    private void OnEnable(){LevelProgress.ProgressReset += OnProgressReset;}

    private void OnDisable(){LevelProgress.ProgressReset -= OnProgressReset;}

    private void Start()
    {
        if (PlayerPrefs.GetInt(_saveKey, 0) == 1)
        {
            CaptureFlipData();
            Quaternion delta = Quaternion.AngleAxis(180f, _axisWorld);
            for (int i = 0; i < _parts.Length; i++)
            {
                Transform p = _parts[i];
                Vector3 pos = _partPivots[i] + delta * (p.position - _partPivots[i]);
                p.SetPositionAndRotation(pos, delta * p.rotation);
            }

            for (int i = 0; i < _risers.Length; i++)
            {
                _risers[i].gameObject.SetActive(true);
                SetRiser(i, _riserOriginalPos[i], _riserOriginalScale[i]);
            }

            IsFlipped = true;
        }
        else
        {
            HideRisersImmediately();
        }
    }

    public void Flip()
    {
        if (IsFlipped || IsBusy) return;

        CaptureFlipData();
        SaveState(true);
        _routine = StartCoroutine(Run(true));
    }

    public void FlipBack()
    {
        if (!IsFlipped || IsBusy) return;

        _routine = StartCoroutine(Run(false));
    }

    private void OnProgressReset()
    {
        PlayerPrefs.DeleteKey(_saveKey);
        if (IsBusy) _resetQueued = true;
        else FlipBack();
    }


    private IEnumerator Run(bool toFlipped)
    {
        // Remember where the parts are right now
        Vector3[] startPos = new Vector3[_parts.Length];
        Quaternion[] startRot = new Quaternion[_parts.Length];
        for (int i = 0; i < _parts.Length; i++)
        {
            startPos[i] = _parts[i].position;
            startRot[i] = _parts[i].rotation;
        }

        // Risers need to be visible before they start to move
        if (toFlipped)
        {
            foreach (Transform r in _risers) r.gameObject.SetActive(true);
        }

        float flipDur = Mathf.Max(0.01f, flipDuration);
        float riseDur = Mathf.Max(0.01f, riseDuration);

        float riseEnd = 0f;
        if (_risers.Length > 0)
            riseEnd = riseDelay + (_risers.Length - 1) * staggerBetweenObjects + riseDur;

        float total = Mathf.Max(flipDur, riseEnd);
        float elapsed = 0f;

        while (elapsed < total)
        {
            elapsed += Time.deltaTime;
            UpdateParts(startPos, startRot, Mathf.Clamp01(elapsed / flipDur));
            UpdateRisers(elapsed, riseDur, toFlipped);
            yield return null;
        }

        UpdateParts(startPos, startRot, 1f);
        UpdateRisers(total + 1f, riseDur, toFlipped);

        IsFlipped = toFlipped;

        if (!toFlipped)
        {
            SaveState(false);
            if (deactivateWhileHidden)
            {
                foreach (Transform r in _risers) r.gameObject.SetActive(false);
            }
        }

        _routine = null;

        if (_resetQueued)
        {
            _resetQueued = false;
            FlipBack();
        }
    }

    private void UpdateParts(Vector3[] startPos, Quaternion[] startRot, float t)
    {
        Quaternion delta = Quaternion.AngleAxis(180f * flipEase.Evaluate(t), _axisWorld);
        for (int i = 0; i < _parts.Length; i++)
        {
            Vector3 pos = _partPivots[i] + delta * (startPos[i] - _partPivots[i]);
            _parts[i].SetPositionAndRotation(pos, delta * startRot[i]);
        }
    }

    private void UpdateRisers(float elapsed, float riseDur, bool rising)
    {
        for (int i = 0; i < _risers.Length; i++)
        {
            float time = Mathf.Clamp01((elapsed - riseDelay - i * staggerBetweenObjects) / riseDur);
            float ease = riseEase.Evaluate(time);

            Vector3 hiddenPos = HiddenPosition(i);
            Vector3 hiddenScl = _riserOriginalScale[i] * hiddenScale;

            Vector3 fromPos = rising ? hiddenPos : _riserOriginalPos[i];
            Vector3 toPos = rising ? _riserOriginalPos[i] : hiddenPos;
            Vector3 fromScl = rising ? hiddenScl : _riserOriginalScale[i];
            Vector3 toScl = rising ? _riserOriginalScale[i] : hiddenScl;

            SetRiser(i, Vector3.LerpUnclamped(fromPos, toPos, ease), Vector3.LerpUnclamped(fromScl, toScl, ease));
        }
    }

    private Vector3 HiddenPosition(int i){return _riserOriginalPos[i] + Vector3.down * hideDepth;}

    private void SetRiser(int i, Vector3 worldPos, Vector3 localScale)
    {
        _risers[i].position = worldPos;
        _risers[i].localScale = localScale;
    }

    private void HideRisersImmediately()
    {
        for (int i = 0; i < _risers.Length; i++)
        {
            SetRiser(i, HiddenPosition(i), _riserOriginalScale[i] * hiddenScale);
            if (deactivateWhileHidden) _risers[i].gameObject.SetActive(false);
        }
    }

    private void CacheParts()
    {
        var list = new List<Transform>();
        if (partsToFlip != null)
        {
            foreach (Transform transform in partsToFlip)
                if (transform != null) list.Add(transform);
        }
        if (list.Count == 0) list.Add(transform);
        _parts = list.ToArray();
        _partPivots = new Vector3[_parts.Length];
    }

    private void CacheRisers()
    {
        var list = new List<Transform>();
        if (risingObjects != null)
        {
            foreach (Transform transform in risingObjects)
                if (transform != null) list.Add(transform);
        }
        _risers = list.ToArray();

        _riserOriginalPos = new Vector3[_risers.Length];
        _riserOriginalScale = new Vector3[_risers.Length];
        for (int i = 0; i < _risers.Length; i++)
        {
            _riserOriginalPos[i] = _risers[i].position;
            _riserOriginalScale[i] = _risers[i].localScale;
        }
    }

    private void CaptureFlipData()
    {
        switch (axis)
        {
            case FlipAxis.Local_Y: _axisWorld = transform.up; break;
            case FlipAxis.Local_Z: _axisWorld = transform.forward; break;
            default:               _axisWorld = transform.right; break;
        }
        _axisWorld.Normalize();

        for (int i = 0; i < _parts.Length; i++)
            _partPivots[i] = RendererCenter(_parts[i]);
    }

    private static Vector3 RendererCenter(Transform t)
    {
        bool found = false;
        Bounds bounds = new Bounds(t.position, Vector3.zero);

        foreach (Renderer renderer in t.GetComponentsInChildren<Renderer>())
        {
            if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer) continue;

            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return found ? bounds.center : t.position;
    }

    private void BuildSaveKey()
    {
        string id = customSaveID;
        if (string.IsNullOrEmpty(id))
        {
            Vector3 position = transform.position;
            id = name + "_" +
                 Mathf.RoundToInt(position.x * 100f) + "_" +
                 Mathf.RoundToInt(position.y * 100f) + "_" +
                 Mathf.RoundToInt(position.z * 100f);
        }

        _saveKey = "HexFlipped_" + gameObject.scene.name + "_" + id;
    }

    [ContextMenu("Clear Save")]
    private void ClearSavedState()
    {
        if (string.IsNullOrEmpty(_saveKey)) BuildSaveKey();
        PlayerPrefs.DeleteKey(_saveKey);
        PlayerPrefs.Save();
    }

    private void SaveState(bool flipped)
    {
        if (flipped) PlayerPrefs.SetInt(_saveKey, 1);
        else PlayerPrefs.DeleteKey(_saveKey);
        PlayerPrefs.Save();
    }
}