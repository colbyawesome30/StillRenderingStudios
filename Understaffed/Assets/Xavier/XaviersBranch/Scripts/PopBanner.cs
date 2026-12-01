using System.Collections;
using TMPro;
using UnityEngine;

public class PopBanner : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [SerializeField] private string message = "";
    [SerializeField] private float popInDuration = 0.35f;
    [SerializeField] private float holdDuration = 1f;
    [SerializeField] private float popOutDuration = 0.25f;
    private Vector3 _fullScale = Vector3.one;
    private bool _captured;
    private Coroutine _routine;

    private void Awake(){Capture(); transform.localScale = Vector3.zero;}

    private void Capture()
    {
        if (_captured) return;
        _captured = true;
        _fullScale = transform.localScale;
        if (label != null && !string.IsNullOrEmpty(message)) label.text = message;
    }

    public void Play()
    {
        Capture();
        gameObject.SetActive(true);

        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        transform.localScale = Vector3.zero;
        float time = 0f;
        float inDuration = Mathf.Max(0.01f, popInDuration);
        while (time < 1f)
        {
            time += Time.unscaledDeltaTime / inDuration;
            transform.localScale = _fullScale * EaseOutBack(Mathf.Clamp01(time));
            yield return null;
        }
        transform.localScale = _fullScale;

        float hold = 0f;
        while (hold < holdDuration)
        {
            hold += Time.unscaledDeltaTime;
            yield return null;
        }

        time = 0f;
        float outDuration = Mathf.Max(0.01f, popOutDuration);
        while (time < 1f)
        {
            time += Time.unscaledDeltaTime / outDuration;
            float pop = Mathf.Clamp01(time);
            transform.localScale = _fullScale * (1f - pop * pop);
            yield return null;
        }

        transform.localScale = Vector3.zero;
        _routine = null;
        gameObject.SetActive(false);
    }

    private static float EaseOutBack(float pop)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = pop - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }
}
