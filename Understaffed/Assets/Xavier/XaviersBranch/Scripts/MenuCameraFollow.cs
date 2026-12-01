using UnityEngine;

public class MenuCameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float smoothTime = 0.3f;
    [SerializeField] private bool useBounds = true;
    [SerializeField] private Renderer[] boundsFromRenderers;
    [SerializeField] private float padding = 2f;
    [SerializeField] private Vector2 minOffset = new Vector2(-10f, -10f);
    [SerializeField] private Vector2 maxOffset = new Vector2(10f, 10f);

    private Vector3 _offset;
    private float _fixedY;
    private Vector2 _min;
    private Vector2 _max;
    private Vector3 _velocity;
    private bool _placed;

    private void Awake()
    {
        if (target == null){enabled = false;return;}
        _offset = transform.position - target.position;
        _fixedY = transform.position.y;
        bool fromRenderers = false;
        Bounds area = default;
        if (boundsFromRenderers != null)
        {
            foreach (Renderer renderer in boundsFromRenderers)
            {
                if (renderer == null) continue;

                if (!fromRenderers)
                {
                    area = renderer.bounds;
                    fromRenderers = true;
                }
                else
                {
                    area.Encapsulate(renderer.bounds);
                }
            }
        }

        if (fromRenderers)
        {
            _min = new Vector2(area.min.x - padding, area.min.z - padding);
            _max = new Vector2(area.max.x + padding, area.max.z + padding);
        }
        else
        {
            _min = new Vector2(target.position.x + minOffset.x, target.position.z + minOffset.y);
            _max = new Vector2(target.position.x + maxOffset.x, target.position.z + maxOffset.y);
        }
    }

    private void LateUpdate()
    {
        Vector3 focus = target.position;

        if (useBounds)
        {
            focus.x = Mathf.Clamp(focus.x, _min.x, _max.x);
            focus.z = Mathf.Clamp(focus.z, _min.y, _max.y);
        }

        Vector3 desired = focus + _offset;
        desired.y = _fixedY;

        //Look at RV
        if (!_placed)
        {
            transform.position = desired;
            _velocity = Vector3.zero;
            _placed = true;
            return;
        }

        transform.position = Vector3.SmoothDamp(
            transform.position, desired, ref _velocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
    }
}
