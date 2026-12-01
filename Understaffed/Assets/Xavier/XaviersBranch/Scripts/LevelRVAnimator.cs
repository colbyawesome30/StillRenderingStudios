using System.Collections;
using UnityEngine;

public class LevelRVAnimator : MonoBehaviour
{
    [SerializeField] private float moveDuration = 0.6f;
    [SerializeField] private Vector3 landingOffset = Vector3.zero;
    [SerializeField] private float shrinkDuration = 1.2f;
    [SerializeField] private float spinsOnEnter = 6f;
    [SerializeField] private float growDuration = 1.2f;
    [SerializeField] private float spinsOnReturn = 4f;

    private Vector3 _originalScale;
    private Quaternion _restRotation;

    private void Awake(){_originalScale = transform.localScale;_restRotation = transform.rotation;}

    public IEnumerator EnterPad(Renderer pad){yield return MoveTo(PadTop(pad) + landingOffset);yield return SpinScale(false);}

    public void HideAtPad(Renderer pad)
    {
        transform.position = PadTop(pad) + landingOffset;
        transform.rotation = _restRotation;
        transform.localScale = Vector3.zero;
    }

    public IEnumerator GrowAtPad(){return SpinScale(true);}

    private static Vector3 PadTop(Renderer pad){Bounds bounds = pad.bounds;return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);}

    private IEnumerator MoveTo(Vector3 target)
    {
        Vector3 from = transform.position;
        float duration = Mathf.Max(0.01f, moveDuration);
        float time = 0f;

        while (time < 1f)
        {
            time += Time.unscaledDeltaTime / duration;
            transform.position = Vector3.Lerp(from, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time)));
            yield return null;
        }

        transform.position = target;
    }

    private IEnumerator SpinScale(bool grow)
    {
        float duration = Mathf.Max(0.05f, grow ? growDuration : shrinkDuration);
        float totalAngle = (grow ? spinsOnReturn : spinsOnEnter) * 360f;
        Quaternion baseRot = grow ? _restRotation : transform.rotation;

        float time = 0f;
        while (time < 1f)
        {
            time += Time.unscaledDeltaTime / duration;
            float p = Mathf.Clamp01(time);
            float size = Mathf.SmoothStep(0f, 1f, p);
            if (!grow) size = 1f - size;

            //spin speeds up when shrinking and spin slows down when growing.
            float angle = grow ? totalAngle * (1f - p) * (1f - p) : totalAngle * p * p;

            transform.localScale = _originalScale * size;
            transform.rotation = Quaternion.AngleAxis(angle, Vector3.up) * baseRot;
            yield return null;
        }

        transform.localScale = grow ? _originalScale : Vector3.zero;
        transform.rotation = baseRot;
    }
}
