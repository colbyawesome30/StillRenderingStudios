using System.Collections;
using UnityEngine;

/// <summary>
/// Put this on an object with a Collider (set to Is Trigger). When the RV enters, the
/// world-space UI pops up from scale 0 to the scale it has in the editor.
/// </summary>
[RequireComponent(typeof(Collider))]
public class PopupZone : MonoBehaviour
{
    [Tooltip("The world-space UI (the Canvas object). Whatever scale it has in the editor " +
             "is the size it pops up to.")]
    [SerializeField] private Transform popup;

    [Tooltip("Tag on your RV (the tag must exist in Tags & Layers).")]
    [SerializeField] private string rvTag = "Player";

    [SerializeField] private float popDuration = 0.35f;
    [SerializeField] private float hideDuration = 0.2f;
    [Tooltip("Shrink the popup away again when the RV leaves the box.")]
    [SerializeField] private bool hideOnExit = true;

    private Vector3 _fullScale;
    private Coroutine _routine;
    private int _inside;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Awake()
    {
        if (popup == null)
        {
            Debug.LogWarning(name + ": no popup assigned.", this);
            enabled = false;
            return;
        }

        // Remember the editor scale, then start hidden
        _fullScale = popup.localScale;
        popup.gameObject.SetActive(true);
        popup.localScale = Vector3.zero;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsRV(other)) return;

        _inside++;
        if (_inside == 1) ScaleTo(_fullScale, popDuration, true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsRV(other)) return;

        _inside = Mathf.Max(0, _inside - 1);
        if (_inside == 0 && hideOnExit) ScaleTo(Vector3.zero, hideDuration, false);
    }

    private void ScaleTo(Vector3 target, float duration, bool pop)
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(ScaleRoutine(target, duration, pop));
    }

    private IEnumerator ScaleRoutine(Vector3 target, float duration, bool pop)
    {
        Vector3 from = popup.localScale;
        duration = Mathf.Max(0.01f, duration);
        float t = 0f;

        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / duration;
            float p = Mathf.Clamp01(t);
            float e = pop ? EaseOutBack(p) : p * p;   // pop overshoots slightly, hide eases in
            popup.localScale = Vector3.LerpUnclamped(from, target, e);
            yield return null;
        }

        popup.localScale = target;
        _routine = null;
    }

    private static float EaseOutBack(float p)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = p - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    // The RV has colliders on itself or its children, so check the tag on the collider, its Rigidbody and its root
    private bool IsRV(Collider other)
    {
        if (other.CompareTag(rvTag)) return true;
        if (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag(rvTag)) return true;
        return other.transform.root.CompareTag(rvTag);
    }
}
